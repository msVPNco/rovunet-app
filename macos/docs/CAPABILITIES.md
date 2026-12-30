## Beta 36 · macOS

| Feature | Scope |
| --- | --- |
| Aether · WARP | Pinned MASQUE H2 with H3 retry, verified HTTPS trace, optional exit filter. Build 41 supports experimental TUN with the updated helper. Verified real HTTPS in the isolated Darwin packet harness only. |
| Free sources | Separate Tor, Mahsa and Anonymous. Official Rovunet Free removed. No standalone Psiphon. |
| Management | Update, edit with identity checks and delete saved subscriptions, including empty ones. Preserve existing startup queue and stale-response protection. |

## 0.2.1 Beta 35

| Area | Evidence and limits |
| --- | --- |
| OpenVPN TCP | The built-in adapter accepts the panel's inline certificate profile with compression forbidden, verifies CA, server role, exact CN and minimum TLS, and waits for handshake before readiness. Protected TCP verifies the peer, waits for the lease and reconnects to that exact address and port using the original interface. UDP retains one session. Loopback and isolated TUN HTTPS verified on arm64. Live packet filter verification pending. No external installer. |
| Status card | Add and Connect share a fixed column inside the card at all widths. The path, verification, transfer rates and totals remain separate. |
| Country | Preserves explicit tags and uses IPFire Location data distributed with Tor for missing server countries. Reuses successful TCP peer observations for five minutes. No extra DNS or API calls. CDN location may differ from exit. |
| Refresh | Open and tray restore queue saved subscriptions separately. Per-source opt-out and an independent six-hour schedule. Late responses after a connection change are discarded. Mixed third-party feeds can only add strict, nonduplicate paths. |
| Donation | One signed 50 GiB limit per group. Shows the shared remainder only with a sample. An explicit null expiry has no one-month cutoff. The legacy signed feed has no usage samples. |
| TUN | Darwin packet fixture covers TLS WebSocket frames and reconnection over IPv4 and IPv6. Existing privileged helper and route selection are unchanged. |
| Login | Optional main-app login item using ServiceManagement. Registration requires a user click. Login and live startup on a new account are pending. |

## Local disconnect checks

The window cancels an occupied engine channel by closing its input and waits for cleanup off the dispatcher. Ordinary idle stop still requests an explicit response. A peer with an unresponsive probe, coalesced address changes, repeated stop, and authorization transfer in a Mac test bundle have local coverage.

## Local arm64 review · 2026-12-27

| Area | Observed coverage |
| --- | --- |
| Shutdown | Native close-event reproduction and application exit, including tray preference. Actual power cycle pending. |
| Test queue | Rolling TCP window, distinct HTTPS proof and UDP handshake, cancellation, scoped metrics and incremental country rows. |
| Feeds | Signed test catalog, shared donation accounting, verified expiry, scoped retirement and encrypted reload. No owner catalog used. |
| Network | Loopback Xray TLS payload, Darwin isolated packet tests for five paths at three MTUs. No installed utun result. |
| UI | Narrow and wide cards, four-language theme matrix, synthetic activity monitor and AppKit stress. |

[Android comparison and test details](LOCAL-MAC-FA.md).

# Capability scope — 0.1.7 Beta 1

Current additions: four-language About/channel/support/QR; direct compatible in-app update download; truthful red/green/old-result colors and stale probe protection; encrypted-store concurrency/failure protection; strict direct Mahsa source handling and hidden public source URLs. See STATUS.md, UPDATER.md and TESTING.md for their tested scope and limits.

Mahsa decryption uses ASCII key/IV, Base64 → AES-128-CBC → PKCS7 → strict UTF-8 JSON, mci/mtn config-only deduplication, then the existing Mac importer. Any failed/empty/unsafe result preserves the previous subscription. The live feed currently fails TLS policy; no full working-feed claim is made. Anonymous partial imports retain explicit review/consent.

The per-family matrix PROTOCOL-EVIDENCE.csv separates import/editor, core config, TCP, UDP, DNS, IPv6, reconnect and both Darwin architectures. Its native columns intentionally remain untested for this candidate. Current host tests total2057; physical results of older versions are not reassigned.

All eleven native engines and six dependencies per architecture retain the previous bytes and their existing limitations. The family table below is the retained dev.6 implementation scope, not a new native test. Current package/version/evidence takes precedence over its historical package labels. Open extensions are tracked in BACKLOG.md and TASK-REGISTRY.json.

## Retained family implementation detail

# جدول قابلیت‌های macOS — 0.1.0-dev.6

این جدول بین واردسازی، تنظیم، باینری واقعی Darwin و عبور داده فرق می‌گذارد.
خروجی این نسخه دو معماری Apple Silicon arm64 و Intel x64 دارد: DMG و PKG با مقصد Applications، هر دو با حداقل macOS 15. مالک اکنون اجرای کانفیگ‌ها، از جمله Soar،
را در dev.3 گزارش کرده است؛ این گزارش تأیید همهٔ پروتکل‌ها یا عبور سراسری داده در
TUN نیست. جزئیات سه ویدیو و ایرادهای باقی‌مانده در OWNER-REVIEW-DEV3.md ثبت شده‌اند.
گزارش اجرای dev.1 به این نسخه تعمیم داده نمی‌شود.

| خانواده/قابلیت | واردسازی | ساخت/ویرایش | موتور macOS | عبور داده و آزمون | بسته |
|---|---|---|---|---|---|
| VLESS TCP/WS/REALITY/XHTTP/gRPC/HTTPUpgrade/mKCP | Core مرجع و افزونهٔ مک | فرم و متن؛ encryption، cs/fm، heartbeat، mtu/tti | Xray هر دو معماری | VLESS TCP واقعی، HTTP/SOCKS و IPv6 روی Windows؛ مک انجام نشده | DMG توسعه |
| VMess و Trojan، cs/fm و لهجهٔ VMess URI/gRPC | افزونهٔ سازگار اندروید | فرم، حفظ متن و گزینه‌ها | Xray Darwin | config موتور واقعی Windows تأیید؛ مک انجام نشده | DMG توسعه |
| Shadowsocks چهار روش قدیمی | مرجع Windows | فرم method/password | Xray Darwin | مک انجام نشده | DMG توسعه |
| SS2022 سه روش AES128/AES256/ChaCha20 | طول کلید و زنجیرهٔ کلید بررسی می‌شود | فرم مستقل، اشتراک/JSON/بستهٔ رمزدار | Xray Darwin | هر سه روش از HTTP و SOCKS با دادهٔ واقعی روی Windows موفق؛ مک نشده | DMG توسعه |
| Hysteria2، mport/hop-interval | محدوده و فاصلهٔ پرش معتبر | فرم استاندارد و فرم hopping | Xray Darwin | پیکربندی با موتور واقعی Windows تأیید؛ اتصال مک/پنل انجام نشده | DMG توسعه |
| WireGuard معمولی تک‌همتا | URI و INI | فرم | Xray Darwin | نتیجهٔ ناموفق مالک در Windows رفع‌شده فرض نشده؛ مک انجام نشده | DMG توسعه |
| AmneziaWG تک‌همتا، گزینه‌های سازگار ۱/۲/۳.۱ | URI و INI | فرم مستقل با پارامترهای بازشونده؛ حفظ کلیدها | موتور مستقل Mihomo/AWG، هر دو Darwin | TCP/UDP رمزدار با helper روی Windows موفق؛ زنجیرهٔ کامل Mac Agent و مک انجام نشده | DMG + سورس متناظر و وابستگی‌ها |
| SOCKS5 | Core مرجع | ساخت و endpoint و متن | Xray Darwin | ورودی SOCKS واقعی در fixtureهای Windows؛ مک نشده | DMG توسعه |
| SSH، DNS+SSH، Naive+SSH | Core مرجع؛ pin اجباری | فرم پایه/endpoint و متن پیشرفته؛ تمام کنترل‌های SSH هنوز هم‌سطح Windows نیستند | helper Darwin | fixtureهای Windows با دامنهٔ TESTING؛ مک نشده | DMG توسعه |
| DNSTT، NoizDNS، VayDNS، Soar | Core مرجع | فرم و گزینه‌ها؛ TCP صریح حفظ می‌شود | helper Darwin | آزمون‌های محلی worker؛ Mac E2E انجام نشده | DMG توسعه |
| NaiveProxy | Core مرجع | فرم و متن؛ فایل موقت خصوصی | Naive Darwin | مک انجام نشده | DMG توسعه |
| Slipstream و Slipstream+SSH | Core مرجع | دریافت خودکار گواهی سرور، تأیید اثرانگشت و pin دامنه؛ واردسازی فایل اختیاری | Darwin + OpenSSL خصوصی و helper دریافت هویت | دریافت واقعی گواهی از سرور رسمی در Linux محلی؛ انتقال دادهٔ مک انجام نشده | DMG و PKG توسعه |
| Tor/Snowflake و پل‌های lyrebird | envelope بومی + اعتبارسنجی پل | فرم پل؛ خالی یعنی پل پیش‌فرض رسمی | Tor/lyrebird هر دو Darwin | Tor واقعی Windows config را تأیید کرد؛ bootstrap/دادهٔ مک انجام نشده | DMG توسعه |
| DoH مستقل | envelope بومی | فرم HTTPS و هشدار DNS-only | DNS در Xray، دادهٔ مستقیم | config تأیید؛ مک نشده؛ VPN داده نیست | DMG توسعه |
| اشتراک/فایل/کلیپ‌بورد/QR/JSON | پیش‌نمایش و علت رد؛ گزینهٔ ناشناخته حذف نمی‌شود | ذخیرهٔ ناقص با انتخاب صریح؛ override و نام محفوظ | API بومی Avalonia و مبدل مک | ۱۴ بانک/feed، roundtrip و merge؛ dialog/clipboard مک نشده | DMG توسعه |
| بستهٔ رمزدار | AES-GCM مرجع با مبدل مک | محدودیت اشتراک حفظ می‌شود؛ INI چندخطی در bundle خطی رد می‌شود و JSON مسیر خروجی آن است | بدون موتور | roundtrip و رمز نادرست آزموده | DMG توسعه |
| لینک رمزدار تکی/قفل | PROTECTED_PROFILE؛ محدودیت دور زده نمی‌شود | ناتمام | — | انجام نشده | ندارد |
| شش بانک DNS، Global Resolver و DNS Pool | آفلاین؛ حداکثر ۲۰۴۸ آدرس در هر نوبت | چهار حالت، فرم خانواده، توقف/ادامه، چندانتخابی، فیلتر/خروجی؛ E2E با Agent جدا | helper Darwin | موتور واقعی روی loopback؛ دادهٔ تونل همهٔ خانواده‌ها روی مک تأیید نشده | DMG آزمایشی |
| پراکسی سیستم و بازیابی | — | فعال؛ مجوز macOS | SCPreferences + نگهبان + سابقهٔ رمزدار | ۲۲ آزمون ساختگی؛ API واقعی مک انجام نشده | DMG آزمایشی |
| TUN سراسری | انتخاب صریح در تنظیمات | سرویس محدود root با نصب یک‌باره؛ UI/Agent عادی | utun/gVisor، SOCKS دارای رمز، DNS موقت | TCP/UDP و IPv4/IPv6/DNS و EOF روی Linux ایزوله؛ مک نشده | DMG و Installer داخل برنامه |
| Kill Switch پایدار و تفکیک دلخواه برنامه‌ها | — | ناتمام | — | انجام نشده | ندارد |
| انتخاب دستی، هنگام خرابی و هوشمند | تنظیم مستقل هر مجموعه | زیرمنوی واحد، مسیر دستی محفوظ؛ حد پنج نامزد، پایش/توقف، ماندگاری و بازگشت | کنترل نشست روی موتورهای موجود؛ آزمون نوبتی در TUN | حالت‌ها و لغو/بازیابی با نشست شبیه‌سازی‌شده؛ جابه‌جایی مک انجام نشده | DMG و PKG توسعه |
| زنجیرهٔ دلخواه | ترکیب‌های آمادهٔ مرجع موجودند | ناتمام | نیاز به orchestration جدا | انجام نشده | ندارد |
| AnyTLS / TUIC / Mieru | URI سازگار با اندروید 5e66f167؛ Mieru تک‌اتصال با mierus:// | فرم و تنظیمات پیشرفته، حفظ گزینه‌ها، اشتراک/JSON/بستهٔ رمزدار | helper مستقل Mihomo Darwin arm64 و x64، متصل به پراکسی و TUN | دادهٔ رمزدار هر سه روی loopback در Windows موفق؛ مک انجام نشده | DMG و PKG همراه سورس متناظر |
| پراکسی برای برنامه‌های انتخابی | — | حالت محلی، پورت ثابت، تلگرام/فایرفاکس/سایر؛ پیوند تنظیم تلگرام | ورودی SOCKS5 و HTTP موجود | ذخیره و پیوند و نشانی واقعی آزموده؛ اجرای تلگرام مک انجام نشده؛ مسیریابی اجباری بر اساس فرایند ندارد | DMG و PKG توسعه |

حداقل macOS برابر 15 است. امضای توسعه با Apple Developer ID و notarization تفاوت
دارد؛ نصب کشیدنی و همهٔ پروتکل‌ها روی مک هنوز باید با همین خروجی آزموده شوند.

اسکن کامل بانک‌های بسیار بزرگ ویندوز هنوز هم‌سطح نشده است. سرویس TUN دسترسی Keychain ندارد؛ UDP به پروتکل سرور وابسته است. تأیید رمز مدیر برای نصب سرویس از مجوز login Keychain جداست.



در dev.5، جست‌وجوی آفلاین در ۶۰٬۳۷۰ نشانی بانک پیش‌فرض ممکن است؛ سقف هر آزمون ۲٬۰۴۸ مورد است. ادامهٔ آزمون، انتقال قبلی را دوباره نمی‌سنجد. نتیجه از مسیر کانفیگ، فهرست DNS سراسری یا مخزن به همان مقصد می‌رود. برنامه هنگام اجرا مجوز کلید موجود را تغییر نمی‌دهد و برای بازیابی پراکسی اقدام نیازمند رمز را فقط با انتخاب کاربر انجام می‌دهد. رفتار بومی این بسته روی مک هنوز آزمایش نشده است.

در dev.6 نشان کنار ساعت بر اساس وضعیت اتصال سفید، زرد، سبز یا قرمز می‌شود. گزارش مالک دربارهٔ عملکرد Tor، منو و DNS در dev.5 ثبت شد. رنگ‌های نشان جدید به بررسی روی مک مقصد نیاز دارند.


بستهٔ AppleSilicon-arm64 از نظر معماری برای M2 هم مناسب است و macOS 15 یا جدیدتر می‌خواهد؛ اجرای M2 هنوز آزموده نشده است. تشخیص لینک HTTPS اشتراک در ورود عمومی مطابق موبایل شد. دریافت و واردسازی دو اشتراک مالک روی Windows با ۱۱ و ۱ کانفیگ موفق بود؛ اجرای همین کانفیگ‌ها روی مک تأیید نشده است.


بستهٔ Intel از همان سورس امکانات dev.6 ساخته شده است؛ تمام ۱۱ موتور x64 و کتابخانه‌هایشان از نظر معماری و فایل نصب بررسی شده‌اند. مدل‌های Air/Pro/iMac/mini/Studio/Pro با Apple Silicon از بستهٔ arm64 استفاده می‌کنند. مدل‌های Intel که macOS 15 را پشتیبانی می‌کنند از بستهٔ x64 استفاده می‌کنند. اجرای واقعی همین بسته‌ها روی مک و امضای Developer ID/notarization هنوز تأیید نشده‌اند.

## 2026-11-13 local-review evidence

| Capability | Status | Evidence scope |
|---|---|---|
| Native arm64 PKG upgrade | Observed on Mac | Stock 0.1.7.1, profiles retained |
| TUN HTTPS | Observed for REALITY 1 | Stock 0.1.7.1, HTTPS 200 and utun90; not all protocols |
| Active/recent card first | Implemented in Local Review 1 | 4 ordering regressions within 1442 passing headless checks; native review recorded in report |
| Installer version copy | Corrected locally | Stock mismatch observed in native Installer; local-review copy reviewed |
| Clean install / Intel | Pending | No new evidence |


## Native owner review — 2026-11-13, Local Review 3

Installed exact arm64 package: Rovunet-macOS-0.1.7.4-Local-Review-3-arm64.pkg.
This is a local modified review based on source snapshot 21d41a565acca8dad64ac9d17adefc3fd13f70ad, not a published release. macOS 27.2.1 (26B131), Apple M3 Pro / Mac15,6, arm64, 18 GiB.
Native/UI results belong to this package; older dev6 results are not reused as acceptance.
The staged, installed and expanded package app each contain 491 files with identical SHA256 content maps. Apple codesign --verify --deep --strict passes. Ad hoc integrity is not Developer ID trust or notarization.
Managed suites: 610 checks, zero failures. Final UI suite: 1539 checks, zero failures. Total deterministic suite: 2149; remote feed/path acceptance is separate.
24 supplied atlas paths were attempted with system-wide TUN; 9 passed both TLS-verified domain and pinned-address HTTPS via utun90. Pass: REALITY 1/2, VLESS Encryption, Naive SOCKS5/SSH, StunTLS SSH, direct SSH, AmneziaWG, Shadowsocks 2022. 14 other paths failed real traffic; Slipstream SSH failed handshake before TUN. These are configuration/network-specific observations, not proof entire protocol families are universally unsupported.
Group test ran only 14 non-DNS paths, 12 succeeded; the 10 DNS profiles were not rerun. Stop/cancel and update disabled/success/failure feedback observed natively. Headless tests also cover no-fast-success DNS consent, refusal, cancellation and stale-result suppression.
Normal disconnect restored en0; controlled UI SIGKILL restored en0 within the first ~1.02-second observation, DNS/proxy matched baseline, direct HTTPS 200. Two full quit/relaunch cycles preserved data without repeated password prompt. Login Keychain lock/deny, logout, sleep/Wi-Fi change and reboot remain untested.
Original beta1 DMG mounted read-only, native Finder displayed Rovunet and Applications icons; no drag replacement was performed over the final installed review. Original package welcome/readme stale 0.1.6 version corrected in source templates.
Live feeds: Mahsa TLS_UNVERIFIED safely rejected; Anonymous 108 accepted / 69 rejected. No TLS bypass. Four private supplied feed bodies imported 11/11/1/1 profiles with no rejects; private bodies are excluded from delivery.
Performance samples are short UI-process measurements under a review/automation session, not battery-life benchmarks. Charging was not altered. Sustained energy, large-list performance, Intel native acceptance, full IPv6/UDP remote parity, updater production publication and persistent kill switch remain open.
Formal Developer ID Application/Installer and notarization deferred: no valid certificate/account entitlement available, owner requested deferral if membership/country restrictions are relevant. Do not call the ad hoc build trusted distribution, and do not disable Gatekeeper.


## Final local review 0.1.7.6 — 2026-11-13
Final UI1647 + latest managed639 =2286 checks, zero failures. Network26 includes real native Xray certificate pin correct/wrong/revoked and destination HTTPS validation. Source import and update flows fixed; Patterniha restored; observed persisted source counts Mahsa9/Anonymous166/Patterniha34. Mac-only per-profile certificate approval is bound to profile ID/content and certificate hash. AnyTLS/TUIC custom pin unsupported; no global TLS bypass.
Initial 24-path TUN matrix belongs to0.1.7.4; final0.1.7.6 retested12 paths,9 pass and WS/XHTTP/Trojan fail. Full DNS retest stopped at owner's request to preserve Codex connectivity. Final short local-only Soar test kept route=en0, received HTTPS200 headers but timed out at3s before body. No native Codex process exclusion implemented.
New build required owner-completed Keychain approval (SecurityAgent automation blocked); clean relaunch of the same final build preserved233 profiles without another prompt. Final long-session idle RSS1410MiB; fresh idle204MiB,CPU0.1% one core. Memory retention and active-session energy remain open.
Known visual issue: long unbroken certificate fingerprint can widen/clip RTL warning text. Owner explicitly queued7-second live latency for the next update; not implemented now. Formal Developer ID/notarization remains deferred. See NATIVE-REVIEW-20261113-FA.txt and UI-OWNER-REVIEW-FA.txt.

Local review 0.1.7.10, 2026-11-13. Completed settings/resolver/profile edits return to their origin after a successful save. Search uses close while empty or applied, and execute for a changed query, with Enter support. Import completion still goes Home. GUI retains a session AuthorizationRef for system proxy operations, passed only over inherited IPC to each guardian. Repeated external-form export/import and preferences reads passed in a signed test app, with no system writes. Actual prompt suppression across reconnect/expiry remains a native acceptance item. UI1707 and Network29 passed. The pinned Mihomo Darwin process-table offsets matched controlled TCP/UDP loopback sockets on this host. TUN data path and engine self-capture acceptance remain open.

Local review 0.1.7.11, 2026-11-13. Collection connection feedback is derived from the active, pending or failed child in that collection, updated without rebuilding the list. Add-existing and Update use the same state-bound removal plan and confirmation, with full encrypted-byte preservation on cancellation. Panel status delegates freshness to the shared StatusSnapshot evaluator, with sample time and monotonic session receipt; a restarted window treats old receipts as unverified. Runtime test assembly locations and hashes are recorded by the UI harness, with optional expected-hash assertions. Real TUN, repeated system-proxy authorization prompts, physical network recovery and battery acceptance remain open.

Local review 0.1.7.12, 2026-11-13. All macOS UI controls use the platform default font; technical labels and diagnostics use Menlo. Rendering preference is OpenGL with Software fallback. A native isolated rendering fixture showed correct full-width content and circular controls with Software and fresh Metal; the owner's long-lived Metal window had stretched content and a right-side gap. The fallback is a local mitigation pending extended resize/display/energy validation. TUN native binaries remain from the accepted same-architecture package. Supersedes the intermediate 0.1.7.10 and 0.1.7.11 installers locally.


## Review 0.1.7.12 handoff, 2026-11-13

Exact installed bundle 0.1.7.12 remains a partial local review. Package SHA256 7e82768015643420d4bc160e54bab571e59c307cf85efe343804ce75c42feaad; source ZIP a4fc62b7c5eae0d5002a3ea0631a1956d6b24b411dae698228b0497484d33046. All 491 installed/staged/expanded payload files match; ad hoc deep/strict integrity passes, not Developer ID/notarization. Source snapshot contains 1358 files and matched the checkout before this handoff and subsequent owner follow-up.

Fresh positive scope: 2387 checks across nine suites, plus 99 additional warning-layout checks (actual localized warning, four languages/three themes/320 width) and 3 installer architecture checks =2489. Headless/fixture/TestVault results are not physical UI, operational panel or Keychain acceptance. Intentional wrong assembly hash exits 1; initial harness loader/path/signature and wrong warning-key attempts are retained and excluded from acceptance.

MAC-0179-REMOVE-01, FRESHNESS-01 and PROVENANCE-01 are fixed with scoped evidence. Full endpoint/override/clone/reappearance binding remains open. ACT03-MACOS-01/02/03/04 remain partial. During an already active owner session, Trojan produced valid HTTPS bodies through utun90 and its local HTTP proxy; this is limited fresh evidence, not a full TUN matrix or HY2 acceptance. Initial short Telegram website TLS timeout and later same-session success are retained separately. No test started/stopped system TUN or wrote system proxy preferences.

System-proxy repeated authorization is OPEN. The owner's password dialog requests changes to system settings. Read-only authdb and authd show system.services.systemconfiguration.network -> authenticate-admin-nonshared timeout30; credentials expired at31.434/35.368 seconds. Retaining AuthorizationRef does not solve expiry. Touch ID versus password cause remains unproven; no policy, password storage or Keychain protection was changed.

Native UI performance remains OPEN: home CPU delta41.39%, settings1.23%, home repeat41.45% of one core with the same active connection. Two-minute RSS541-544MiB; sample physical footprint672MiB/peak698MiB. This is not a battery benchmark, leak diagnosis or proof of a renderer cause. Long-duration energy, display changes, recovery/sleep/Wi-Fi/reboot/Keychain deny, Intel, kill switch and native Codex exclusion remain open.

Owner follow-up after freezing the 0.1.7.12 report: pause marquee animation/shared clock without window focus and preserve position on return. Live latency was initially off; it is now observed enabled with refreshed active-card values. Fresh GUI probes were not propagated to the connection-status banner, explaining contradictory unverified text. These code fixes belong to candidate0.1.7.13, not retroactive 0.1.7.12 success. Native acceptance/install of that candidate must be recorded separately; preserve the active connection.


## Installed follow-up 0.1.7.13, 2026-11-13
The owner disconnected the active tunnel and authorized installation. Bundle/receipt now identify0.1.7.13. All491 installed/staged/expanded payload files match, ad hoc deep/strict integrity passes, native helper unchanged. Exact staged DLL UI suite1750 passes; 14 added checks cover focus/clock lifecycle and session-bound live status. Native observation showed live Trojan1239ms at19:03:46 and matching verified hero/collection/footer. Later owner TUN activation was observed, not initiated by the test harness. Marquee pause is installed; native focus/energy A/B remains an acceptance gate. An older network-change notice was also still present and is an open follow-up. Main report0.1.7.12 evidence and its source ZIP are frozen separately; this install does not retroactively fix that artifact.

## 0.1.7.14 observed paths

The US HY2 profile and Canadian HY2, Trojan TLS, VLESS WS and VLESS XHTTP profiles transferred a matching HTTPS body through isolated Darwin packet processing. Ordinary WireGuard remained deferred. These checks concern the specific client profiles and target. System-wide settings, UDP and IPv6 on the production servers, Telegram's native protocol and recovery have separate evidence requirements.

## Final installed acceptance0.1.7.14

Canada HY2/SALAMANDER on the owner's original server.example.invalid:443 profile resolved to198.51.100.66 and transferred matching577-byte HTTPS200 responses through HTTP/SOCKS and isolated Darwin TUN on physical Wi-Fi en0 after installation. The installed Agent reported https-payload/Verified=true in1008ms. DNS within the isolated packet path matched. Global TUN and other applications retain their own acceptance gates.


## Publication and next-update checkpoint 2026-11-14

Public0.1.7-beta is frozen internal build0.1.7.14. Apple Silicon local proxy/UI evidence is positive; global TUN/recovery/kill-switch remain experimental. Intel x64 is an additional cross-built package, NOT TESTED on physical Intel hardware. Owner-reported VLESS WS TLS failure remains open; a runtime-only pre-resolution fix exists in the working checkout with a passing local native WS fixture, but is not in either released architecture.


## Candidate 0.1.7.15 — 2026-11-14

The native WS outer endpoint is resolved before a TUN session changes DNS. A bounded session-only IP list preserves both families and retries candidates without changing any of the88 profile fields, WS Host, SNI or certificate verification. Local native TLS tests include valid transfer, unreachable candidates, wrong SNI/certificate rejection, TLS fragmentation and incomplete HTTP bodies. The owner-supplied WS profile transferred a full577-byte verified HTTPS body through installed-baseline and candidate local HTTP/SOCKS, then matching DNS/HTTPS through isolated Darwin packet processing. The system route stayed en0. These are not global-TUN acceptance or proof that every WS failure is fixed.

Private status2 has its own strict model/store and canonical lowercase32-hex/no-query v2 mappings. Null, exact mathematical int64, confirmed/pending, explicit limit/expiry kinds, hold/archived, HTTP Date/generated/sample times are distinct. Server/account/period revision and confirmed highwater persist across alias/token rotation and restart; old periods and late plans are rejected. Legacy status1/feed1 remain independent.503/502/404 preserve authoritative history as stale/unknown. No public panel production endpoint or server settings were changed/tested.

Collection view state now permits one open collection or all closed, normalizes legacy preferences and keeps connect/select independent. Sharing-restricted native profiles show disabled export/QR actions with a reason; restrictions are preserved. Shareable document and QR roundtrips pass. The supplied WS profile has sharing disabled, so export/QR rejection for that profile is expected.

Reduced-motion is an optional persisted setting. Native same-window six-second A/B samples: moving21.78/18.33% of one CPU core; reduced-motion0.98/0.29%; minimized0.27%. Reduced mode had zero animation ticks/transforms. No battery-life, overnight or long-term memory guarantee is inferred.

The ready .14 preview remains unchanged at macos-v0.1.7-beta. Nine public README/platform documents were updated on main at ac606f15dc8dd283a4d5247a2cca1877f643bd97. Candidate .15 is separate. Global routing/recovery/kill-switch acceptance, bounded authenticated proxy RPC/repeated admin prompts, trusted Apple signing/notarization, physical Intel acceptance, ordinary WireGuard and production panel HTTPS remain open. All four ACT03 remain partial;33+5 obligations are retained.


## Installed-update candidate 0.1.7.16 — 2026-11-14

Owner-reported US subscription update failure reproduced as INVALID_STATUS in the legacy account parser. The HTTPS feed returned 30 items; status1 reported partial usage with a null limit and null sampled_at. The shared Windows parser required a finite cap. A macOS-only compatibility adapter now accepts this precise nullable-limit/known-partial-usage shape while retaining strict identifiers, types, revision, timestamps, duplicate/unknown-field rejection and account identity/replay checks. Null limit remains unknown, never advertised as unlimited. Shared Core/Windows files unchanged. A memory-only probe accepted all 30 live items and a 24-to-30 merge retained selection/pins/source identity. No protocol connection was initiated; actual traffic for the six additions is not claimed. UI regression1844 checks (without the optional three exact-assembly hash assertions), panel/state/sharing90 checks pass. Installation/packaged-assembly acceptance are recorded separately in the new handoff. Public macos-v0.1.7-beta remains internal.14; no new publication.

The owner requested HTML interface concepts and local USB independence. These are previews only, not an installed HTML renderer or a performance guarantee. Native runtime/TUN/Keychain privileges remain unchanged. Four ACT03 and all33+5 inherited obligations remain tracked. The repeated system-proxy authorization and disruptive global recovery gates are still open.


### Final .16 owner follow-up: path modes and test deadlines

Three per-collection choices are explicit: Manual; replacement on failure/failed connection; Smart only at half the current median latency or less. Existing two-minute minimum stay and three successful samples are retained. Switching monitoring policy can adopt the current established session without reconnecting; explicit disconnect/manual takeover still owns cancellation. Initial automatic selection honors the collection preferred path before last-connected order. With global TUN, independent candidate comparison is still gated; an explicit menu note exposes that limit rather than claiming Smart works under TUN. Failover remains separately available.

Each temporary group-test attempt now bounds connection startup plus the HTTPS result:12s for fast families,45s for DNS/Tor. Stability tests repeat this per attempt. The existing active live-probe deadline remains5s. Deadline expiry marks that path failed and proceeds to the next, while owner cancellation stops the group. A regression uses a deliberately hanging fixture and then a healthy path to verify continuation without host network changes. A controller fixture verifies policy adoption makes zero new connects/disconnects. Final exact-package assertion totals and native installation outcome are in the new handoff, not retroactively added to older artifacts.


## Internal 0.1.7.17 — 2026-11-14

Quick/card test: TCP endpoint handshake for TCP paths, ICMP host echo for UDP/QUIC paths, three-second deadline, independent persisted results. It measures reachability only; ICMP can be filtered and no payload/authentication is validated. Precise HTTPS remains the explicit data verification path and active verified monitoring remains separate. No ping test starts a tunnel or requires administrator access.

Slipstream public certificate: automatic first enrollment and encrypted domain-scoped reuse, under the owner's first-use policy (TOFU; no independent identity proof on initial enrollment). Known changed pins are rejected. The existing per-profile TLS exception command retrieves/stores its exact pin without a second page; no global TLS bypass. SSH approval, arbitrary client private keys, certificate expiry/rotation remediation, global TUN acceptance and physical Intel acceptance are outside this change.


## Internal 0.1.7.18 — 2026-11-14

Quick TCP uses endpoint connect only. Quick UDP uses real protocol evidence: HY2 authentication; WireGuard/AWG authenticated Noise receipt; TUIC/Mieru small matching DNS-over-TCP response carried inside the UDP transport to avoid a false pass from a lazy QUIC/local socket. UDP relay is not a prerequisite for that quick check. DNS-profile quick testing uses the helper's authenticated server-handshake marker. Unsupported dialects return unavailable, never an ICMP substitute. Quick proof is separate from full HTTPS data verification and does not establish general throughput, all destinations or TUN correctness.

WG/TUIC US profile credentials and servers were shown working through a diagnostic HY2 path, but direct UDP access remains unsuccessful from this network. No automatic chaining or server firewall change is shipped. The exact same inner profile data was used in the direct/nested diagnostic. The new native adapter is built for ARM and Intel; physical Intel acceptance remains open.

Other UDP core dialects use their original full profile in a temporary local-only Agent plus a small DNS-over-TCP reply, preserving masks and TLS options rather than discarding them. No direct retry or destination HTTPS GET occurs. Loopback fixtures reject wrong IDs and rejected CONNECT responses. The four-second attempt deadline is followed by bounded Agent shutdown cleanup. Unsupported/unavailable engines remain unavailable.


## Local0.1.7.19 delta (not public acceptance)

| Capability | Local implementation/evidence | Remaining limit |
|---|---|---|
| Panel Slipstream certificate | Strict same-origin companion, DER hash, source/account/period/item/domain binding, first-use confirmation, stored-pin priority and explicit recovery | 2026-11-15 server45 legacy companion returned404; both GUI preflights blocked; no session/device-cap API |
| Legacy certificate migration | Same certificate and unambiguous source required; old records retained; cross-source domain sharing refused | Ambiguous cases require explicit per-profile recovery |
| Feed fixtures | Original30/29/6/6 inventory, per-item import and preserved merge identity |28/27/5/5 accepted from supplied fixtures; invalid/unknown cases reported |
| Status2 and binary units | Existing strict int64/store preserved; supplied7positive/4negative examples and legacy unlimited; GiB/MiB/KiB labels | No automatic renderer opt-in or new live status2 claim |
| Native runtime | All11 engines and dev.4 TUN helper reused unchanged from .18 | No full native rebuild, Intel hardware or global TUN acceptance |
| .19 direct fast paths, server45 |18/20 complete HTTPS200/577-byte matching-hash transfers; three SSH paths reuse installed GUI pins | Direct WG/TUIC quick and payload still fail; historical HY2 nesting remains diagnostic only |
| .19 DNS resolver variants, server45 | Four non-SSH paths pass TCP8.8.8.8/1.1.1.1 and same-resolverTCP8.8.8.8 controls | Original UDP short checks fail; four DNS SSH paths await trust/payload; no stored transport override applied |


## 2026-11-15 saved DNS TCP / SSH follow-up

| .19 saved DNS TCP follow-up | All8 server45 Soar/DNSTT/NoizDNS/VayDNS non-SSH/SSH GUI paths pass full HTTPS and preserve local overrides after refresh | Small577-byte request only; VayDNS slow/transient attempt retained; no OS TUN claim |
| Legacy Slipstream companion routing | Canonical Panel201 source defect reproduced; minimal matcher patch and regression supplied | Not deployed; live file/generation still needs Panel verification; no new trust accepted |


## 2026-11-15 unreleased scanner layout correction

Compact DNS result rows keep address/selection, DNS latency and separate DNS/tunnel/HTTPS states visible; technical details use a scoped disclosure, while active progress/errors remain visible. Release build and2139 headless UI checks passed (0 failures), including bounded collapsed height and independent expansion/selection. Source only: installed .19 unchanged; no live/network/TUN action. Installer and physical macOS verification remain pending. Owner reports Canada Panel2.0.2 passes all routes except TUIC across multiple apps; this is owner evidence, not new macOS acceptance.


## Installed0.1.7.20 scanner layout update

Internal0.1.7.20 packaged forARM/Intel and installed/opened on the ownerARM Mac. All492 installed files match the signed package payload;2139 UI assertions passed. DNS/system proxy snapshots stayed identical, default route en0, no active engines. Scanner row compaction only; no network protocol or trust change. Native engines/helper reused from19; physicalIntel and physical scanner-layout feedback remain pending. Public release HOLD. See installation receipt in the local0.1.7.20 delivery; the source snapshot records build-time bytes and later documentation is operational evidence.


## Owner acceptance and preview readiness —2026-11-15

Owner feedback on2026-11-15 accepts the actual0.1.7.20 scanner UI and reports excellent daily TUN operation. Daily-use acceptance is distinct from forced-termination/sleep-wake recovery and kill-switch gates, which remain open. Apple Developer ID/notarization is currently unavailable to the owner and is not an absolute preview blocker; local signing must be disclosed. A preview with explicit limits is recommended for manager/owner review; public publication HOLD has not been lifted by this readiness assessment. Intel hardware remains untested. Canada Panel2.0.2/TUIC observations remain owner reports, separate from historical server45 evidence.


## Public0.1.8 Beta evidence scope —2026-11-15
Public assets reuse installed internal20 bytes. ARM installation/UI checks and owner daily TUN use are accepted; Intel hardware, forced-termination/sleep-wake recovery and kill-switch acceptance remain incomplete. Ad hoc signing only; no Developer ID/notarization. The four-language release/Mac guides explain official per-file System Settings → Privacy & Security → Open Anyway, manual owner approval, preserving data and no global Gatekeeper disable. Quick protocol checks remain distinct from full HTTPS payload results. Historical19 positive18/20 fast and8/8 TCP DNS/SSH results are not a fresh20 sweep; owner Canada2.0.2/TUIC observations are a separate evidence class. Current publication status is public prerelease, superseding historical local-HOLD labels without asserting complete protocol parity.

### Build 31 update delivery

Update delivery targets macOS 15+ on Apple Silicon and Intel. Intel includes rebuilt TUN/OpenVPN, with the remaining native engines inherited from the earlier Intel bundle; runtime parity is unverified.

## Beta 34 candidate only
TrustTunnel (HTTP/2 & QUIC HTTP/3): import, manual editor, separate isolated native helper and authenticated SOCKS relay wired. Native test status pending. System TUN deliberately blocked for TrustTunnel; existing TUN behavior for other protocols remains unchanged.

## Cross-platform comparison, Beta 34 Design Review 02
Reference candidates: Windows RV-WIN-016 e415af691a813b65d20aa312382e0c9f80bf8edc (Windows CI 50679606112 succeeded); Android Code 71 ba0db7b413532f9d3c6e24b5f61caf38b0df2a53 (APK CI 50696314591 succeeded). Shared domain fixtures include SS2022, native wrappers, strict IPC, chain DNS policy, TUIC/AWG/AnyTLS. Mac retains OpenVPN, independent country facets, filtered quick/HTTPS scope, preserved quick ordering, TrustTunnel h2/h3 relay, official pinned Free metadata, update validation and existing platform-specific stores. Native TUN/UDP recovery, real public Free routes, hardware installation, upgrade/recovery and visual review of the exact new package require separate evidence. Do not infer full platform equivalence from shared unit tests.
