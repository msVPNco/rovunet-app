//    Rovunet OpenVPN bridge — minimal JNI wrapper around the OpenVPN 3 core.
//
//    The core is compiled into this shared object from the unmodified upstream
//    sources (OpenVPN/openvpn3, release/3.11.8). This file only adapts it:
//      * tun interface construction is delegated to Kotlin through a small
//        callback object, because only VpnService can create a tun device on
//        Android and the addresses/routes are pushed by the server;
//      * connect() runs on the calling (Kotlin) thread and blocks, as the core
//        documents; state and log lines are polled from Kotlin instead of being
//        pushed back through JNI callbacks from the worker thread.
//
//    SPDX-License-Identifier: AGPL-3.0-only

#include <jni.h>
#include <unistd.h>

#include <atomic>
#include <mutex>
#include <string>

#include <client/ovpncli.cpp>

namespace {

using namespace openvpn;

// Tun builder operations passed to Kotlin.
enum Op : jint
{
    OP_NEW = 1,
    OP_SET_MTU = 2,
    OP_ADD_ADDRESS = 3,
    OP_ADD_ROUTE = 4,
    OP_EXCLUDE_ROUTE = 5,
    OP_REROUTE_GW = 6,
    OP_SET_DNS = 7,
    OP_SET_SESSION = 8,
    OP_ALLOW_FAMILY = 9,
    OP_TEARDOWN = 10,
};

// Connection states reported to Kotlin.
enum State : jint
{
    STATE_IDLE = 0,
    STATE_CONNECTING = 1,
    STATE_CONNECTED = 2,
    STATE_FAILED = 3,
    STATE_STOPPED = 4,
};

struct Holder
{
    JavaVM *vm = nullptr;
    jobject cb = nullptr;              // global ref to app.slipnet.tunnel.OpenVpnTunBuilder
    jmethodID cbMethod = nullptr;      // boolean cb(int op, String s1, String s2, int i1, int i2, boolean b1, boolean b2)
    jmethodID establishMethod = nullptr; // int establish()
    ClientAPI::OpenVPNClient *client = nullptr;

    std::atomic<int> state{STATE_IDLE};
    std::atomic<bool> running{false};

    std::mutex errorMutex;
    std::string lastError;

    std::mutex logMutex;
    std::string logBuffer;

    JNIEnv *env()
    {
        JNIEnv *e = nullptr;
        if (vm->GetEnv(reinterpret_cast<void **>(&e), JNI_VERSION_1_6) != JNI_OK)
        {
            if (vm->AttachCurrentThread(&e, nullptr) != JNI_OK)
                return nullptr;
        }
        return e;
    }

    bool call(int op, const std::string &s1, const std::string &s2, int i1, int i2, bool b1, bool b2)
    {
        if (!cb || !cbMethod)
            return false;
        JNIEnv *e = env();
        if (!e)
            return false;
        jstring js1 = e->NewStringUTF(s1.c_str());
        jstring js2 = e->NewStringUTF(s2.c_str());
        jboolean result = e->CallBooleanMethod(cb, cbMethod, static_cast<jint>(op), js1, js2,
                                               static_cast<jint>(i1), static_cast<jint>(i2),
                                               static_cast<jboolean>(b1), static_cast<jboolean>(b2));
        e->DeleteLocalRef(js1);
        e->DeleteLocalRef(js2);
        if (e->ExceptionCheck())
        {
            e->ExceptionClear();
            return false;
        }
        return result == JNI_TRUE;
    }

    int establish()
    {
        if (!cb || !establishMethod)
            return -1;
        JNIEnv *e = env();
        if (!e)
            return -1;
        jint fd = e->CallIntMethod(cb, establishMethod);
        if (e->ExceptionCheck())
        {
            e->ExceptionClear();
            return -1;
        }
        return fd;
    }

    void setError(const std::string &message)
    {
        std::lock_guard<std::mutex> lock(errorMutex);
        if (lastError.empty())
            lastError = message;
    }

    void appendLog(const std::string &line)
    {
        std::lock_guard<std::mutex> lock(logMutex);
        logBuffer += line;
        if (!logBuffer.empty() && logBuffer.back() != '\n')
            logBuffer += '\n';
        // Keep the buffer bounded; only recent lines are diagnostics.
        if (logBuffer.size() > 64 * 1024)
            logBuffer.erase(0, logBuffer.size() - 32 * 1024);
    }
};

class AndroidClient : public ClientAPI::OpenVPNClient
{
  public:
    explicit AndroidClient(Holder *holder)
        : holder_(holder)
    {
    }

    bool tun_builder_new() override
    {
        return holder_->call(OP_NEW, "", "", 0, 0, false, false);
    }

    bool tun_builder_set_layer(int) override
    {
        return true;
    }

    bool tun_builder_set_remote_address(const std::string &, bool) override
    {
        return true;
    }

    bool tun_builder_add_address(const std::string &address, int prefix_length, const std::string &gateway,
                                 bool ipv6, bool net30) override
    {
        return holder_->call(OP_ADD_ADDRESS, address, gateway, prefix_length, 0, ipv6, net30);
    }

    bool tun_builder_reroute_gw(bool ipv4, bool ipv6, unsigned int flags) override
    {
        return holder_->call(OP_REROUTE_GW, "", "", static_cast<int>(flags), 0, ipv4, ipv6);
    }

    bool tun_builder_add_route(const std::string &address, int prefix_length, int metric, bool ipv6) override
    {
        return holder_->call(OP_ADD_ROUTE, address, "", prefix_length, metric, ipv6, false);
    }

    bool tun_builder_exclude_route(const std::string &address, int prefix_length, int metric, bool ipv6) override
    {
        return holder_->call(OP_EXCLUDE_ROUTE, address, "", prefix_length, metric, ipv6, false);
    }

    bool tun_builder_set_dns_options(const DnsOptions &dns) override
    {
        std::string servers;
        for (const auto &entry : dns.servers)
        {
            for (const auto &address : entry.second.addresses)
            {
                if (!servers.empty())
                    servers += ",";
                servers += address.address;
            }
        }
        return holder_->call(OP_SET_DNS, servers, "", 0, 0, false, false);
    }

    bool tun_builder_set_mtu(int mtu) override
    {
        return holder_->call(OP_SET_MTU, "", "", mtu, 0, false, false);
    }

    bool tun_builder_set_session_name(const std::string &name) override
    {
        return holder_->call(OP_SET_SESSION, name, "", 0, 0, false, false);
    }

    bool tun_builder_set_allow_family(int fam, bool allow) override
    {
        return holder_->call(OP_ALLOW_FAMILY, "", "", fam, 0, allow, false);
    }

    bool tun_builder_persist() override
    {
        // The VpnService interface is owned by Kotlin and rebuilt per session.
        return false;
    }

    int tun_builder_establish() override
    {
        return holder_->establish();
    }

    void tun_builder_teardown(bool disconnect) override
    {
        holder_->call(OP_TEARDOWN, "", "", 0, 0, disconnect, false);
    }

    // The app process is excluded from the VPN through addDisallowedApplication,
    // so transport sockets already bypass the tunnel.
    bool socket_protect(openvpn_io::detail::socket_type, std::string, bool) override
    {
        return true;
    }

    void event(const ClientAPI::Event &e) override
    {
        if (e.name == "CONNECTED")
        {
            holder_->state = STATE_CONNECTED;
        }
        else if (e.name == "DISCONNECTED")
        {
            if (holder_->state != STATE_FAILED)
                holder_->state = STATE_STOPPED;
        }
        else if (e.name == "AUTH_FAILED")
        {
            holder_->setError(e.info.empty() ? "AUTH_FAILED" : e.info);
            holder_->state = STATE_FAILED;
        }
        else if (e.error)
        {
            holder_->setError(e.info.empty() ? e.name : (e.name + ": " + e.info));
            if (e.fatal)
                holder_->state = STATE_FAILED;
        }
        holder_->appendLog("EVENT " + e.name + (e.info.empty() ? "" : (": " + e.info)));
    }

    void acc_event(const ClientAPI::AppCustomControlMessageEvent &) override
    {
    }

    void log(const ClientAPI::LogInfo &info) override
    {
        holder_->appendLog(info.text);
    }

    void external_pki_cert_request(ClientAPI::ExternalPKICertRequest &) override
    {
    }

    void external_pki_sign_request(ClientAPI::ExternalPKISignRequest &) override
    {
    }

    bool pause_on_connection_timeout() override
    {
        return false;
    }

  private:
    Holder *holder_;
};

Holder *holder(jlong handle)
{
    return reinterpret_cast<Holder *>(handle);
}

} // namespace

extern "C" {

JNIEXPORT jlong JNICALL nativeCreate(JNIEnv *env, jobject, jobject callback)
{
    auto *h = new Holder();
    env->GetJavaVM(&h->vm);
    if (callback)
    {
        h->cb = env->NewGlobalRef(callback);
        jclass cls = env->GetObjectClass(callback);
        h->cbMethod = env->GetMethodID(cls, "cb", "(ILjava/lang/String;Ljava/lang/String;IIZZ)Z");
        h->establishMethod = env->GetMethodID(cls, "establish", "()I");
        env->DeleteLocalRef(cls);
        if (!h->cbMethod || !h->establishMethod)
        {
            if (env->ExceptionCheck())
                env->ExceptionClear();
            if (h->cb)
                env->DeleteGlobalRef(h->cb);
            h->cb = nullptr;
            delete h;
            return 0;
        }
    }
    h->client = new AndroidClient(h);
    return reinterpret_cast<jlong>(h);
}

JNIEXPORT jstring JNICALL nativePrepare(JNIEnv *env, jobject, jlong handle, jstring config,
                                        jstring username, jstring password)
{
    Holder *h = holder(handle);
    if (!h || !h->client)
        return env->NewStringUTF("OpenVPN client is not initialized");

    const char *configChars = env->GetStringUTFChars(config, nullptr);
    std::string configText(configChars ? configChars : "");
    env->ReleaseStringUTFChars(config, configChars);

    const char *userChars = username ? env->GetStringUTFChars(username, nullptr) : nullptr;
    std::string user(userChars ? userChars : "");
    if (userChars)
        env->ReleaseStringUTFChars(username, userChars);

    const char *passChars = password ? env->GetStringUTFChars(password, nullptr) : nullptr;
    std::string pass(passChars ? passChars : "");
    if (passChars)
        env->ReleaseStringUTFChars(password, passChars);

    if (configText.empty())
        return env->NewStringUTF("OpenVPN profile is empty");

    try
    {
        ClientAPI::Config cfg;
        cfg.content = configText;
        cfg.guiVersion = "Rovunet 0.3.0";
        cfg.info = true;
        cfg.echo = true;
        cfg.tunPersist = false;
        cfg.autologinSessions = true;
        cfg.retryOnAuthFailed = false;
        cfg.connTimeout = 0;

        ClientAPI::EvalConfig eval = h->client->eval_config(cfg);
        if (eval.error)
            return env->NewStringUTF(eval.message.empty() ? "Invalid OpenVPN profile" : eval.message.c_str());

        ClientAPI::ProvideCreds creds;
        creds.username = user;
        creds.password = pass;
        ClientAPI::Status status = h->client->provide_creds(creds);
        if (status.error)
            return env->NewStringUTF(status.message.empty() ? "OpenVPN credentials rejected" : status.message.c_str());
    }
    catch (const std::exception &e)
    {
        return env->NewStringUTF(e.what());
    }
    catch (...)
    {
        return env->NewStringUTF("OpenVPN profile could not be parsed");
    }
    return env->NewStringUTF("");
}

JNIEXPORT jint JNICALL nativeRun(JNIEnv *, jobject, jlong handle)
{
    Holder *h = holder(handle);
    if (!h || !h->client)
        return 1;
    h->state = STATE_CONNECTING;
    h->running = true;
    int result = 0;
    try
    {
        ClientAPI::Status status = h->client->connect();
        if (status.error)
        {
            h->setError(status.message.empty() ? "OpenVPN connection failed" : status.message);
            if (h->state != STATE_FAILED)
                h->state = STATE_FAILED;
            result = 1;
        }
        else if (h->state != STATE_FAILED)
        {
            h->state = STATE_STOPPED;
        }
    }
    catch (const std::exception &e)
    {
        h->setError(e.what());
        h->state = STATE_FAILED;
        result = 1;
    }
    catch (...)
    {
        h->setError("OpenVPN connection failed");
        h->state = STATE_FAILED;
        result = 1;
    }
    h->running = false;
    return result;
}

JNIEXPORT void JNICALL nativeStop(JNIEnv *, jobject, jlong handle)
{
    Holder *h = holder(handle);
    if (h && h->client)
        h->client->stop();
}

JNIEXPORT jint JNICALL nativeState(JNIEnv *, jobject, jlong handle)
{
    Holder *h = holder(handle);
    return h ? h->state.load() : STATE_IDLE;
}

JNIEXPORT jstring JNICALL nativeLastError(JNIEnv *env, jobject, jlong handle)
{
    Holder *h = holder(handle);
    if (!h)
        return env->NewStringUTF("");
    std::lock_guard<std::mutex> lock(h->errorMutex);
    return env->NewStringUTF(h->lastError.c_str());
}

JNIEXPORT jstring JNICALL nativeDrainLogs(JNIEnv *env, jobject, jlong handle)
{
    Holder *h = holder(handle);
    if (!h)
        return env->NewStringUTF("");
    std::lock_guard<std::mutex> lock(h->logMutex);
    std::string out;
    out.swap(h->logBuffer);
    return env->NewStringUTF(out.c_str());
}

JNIEXPORT jlongArray JNICALL nativeStats(JNIEnv *env, jobject, jlong handle)
{
    jlong values[2] = {0, 0};
    Holder *h = holder(handle);
    if (h && h->client)
    {
        try
        {
            ClientAPI::TransportStats transport = h->client->transport_stats();
            values[0] = transport.bytesIn;
            values[1] = transport.bytesOut;
        }
        catch (...)
        {
        }
    }
    jlongArray array = env->NewLongArray(2);
    env->SetLongArrayRegion(array, 0, 2, values);
    return array;
}

JNIEXPORT void JNICALL nativeDestroy(JNIEnv *env, jobject, jlong handle)
{
    Holder *h = holder(handle);
    if (!h)
        return;
    if (h->client)
    {
        try
        {
            h->client->stop();
        }
        catch (...)
        {
        }
        delete h->client;
        h->client = nullptr;
    }
    if (h->cb)
        env->DeleteGlobalRef(h->cb);
    delete h;
}

} // extern "C"

JNIEXPORT jint JNICALL JNI_OnLoad(JavaVM *vm, void *)
{
    JNIEnv *env = nullptr;
    if (vm->GetEnv(reinterpret_cast<void **>(&env), JNI_VERSION_1_6) != JNI_OK)
        return JNI_ERR;

    jclass cls = env->FindClass("app/slipnet/tunnel/OpenVpnBridge");
    if (!cls)
        return JNI_ERR;

    static const JNINativeMethod methods[] = {
        {const_cast<char *>("nativeCreate"), const_cast<char *>("(Ljava/lang/Object;)J"), reinterpret_cast<void *>(nativeCreate)},
        {const_cast<char *>("nativePrepare"), const_cast<char *>("(JLjava/lang/String;Ljava/lang/String;Ljava/lang/String;)Ljava/lang/String;"), reinterpret_cast<void *>(nativePrepare)},
        {const_cast<char *>("nativeRun"), const_cast<char *>("(J)I"), reinterpret_cast<void *>(nativeRun)},
        {const_cast<char *>("nativeStop"), const_cast<char *>("(J)V"), reinterpret_cast<void *>(nativeStop)},
        {const_cast<char *>("nativeState"), const_cast<char *>("(J)I"), reinterpret_cast<void *>(nativeState)},
        {const_cast<char *>("nativeLastError"), const_cast<char *>("(J)Ljava/lang/String;"), reinterpret_cast<void *>(nativeLastError)},
        {const_cast<char *>("nativeDrainLogs"), const_cast<char *>("(J)Ljava/lang/String;"), reinterpret_cast<void *>(nativeDrainLogs)},
        {const_cast<char *>("nativeStats"), const_cast<char *>("(J)[J"), reinterpret_cast<void *>(nativeStats)},
        {const_cast<char *>("nativeDestroy"), const_cast<char *>("(J)V"), reinterpret_cast<void *>(nativeDestroy)},
    };

    if (env->RegisterNatives(cls, methods, sizeof(methods) / sizeof(methods[0])) != JNI_OK)
        return JNI_ERR;
    env->DeleteLocalRef(cls);
    return JNI_VERSION_1_6;
}
