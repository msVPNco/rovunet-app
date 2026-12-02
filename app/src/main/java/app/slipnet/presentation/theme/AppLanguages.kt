package app.slipnet.presentation.theme

import android.content.Context
import android.content.res.Configuration
import java.util.Locale

internal object AppLanguages {
    private const val preferencesName = "rovunet_ui"
    const val preferenceKey = "language"
    const val system = "system"

    val options: Map<String, String> = linkedMapOf(
        "en" to "English", "fa" to "فارسی", "zh" to "简体中文", "ru" to "Русский",
        "ar" to "العربية", "tr" to "Türkçe", "my" to "မြန်မာ", "ur" to "اردو",
        "hi" to "हिन्दी", "bn" to "বাংলা", "es" to "Español", "fr" to "Français",
        "pt" to "Português", "vi" to "Tiếng Việt", "id" to "Bahasa Indonesia", "th" to "ไทย"
    )
    val welcomeOrder = (listOf("fa", "en", "ru", "zh") + options.keys).distinct()

    fun preferences(context: Context) = context.getSharedPreferences(preferencesName, Context.MODE_PRIVATE)
    fun read(context: Context): String = preferences(context).getString(preferenceKey, system) ?: system
    fun select(context: Context, code: String) {
        require(code in options)
        preferences(context).edit().putString(preferenceKey, code).apply()
    }

    fun locale(code: String?): Locale? = code?.takeIf { it in options }?.let {
        Locale.forLanguageTag(if (it == "zh") "zh-Hans" else it)
    }

    fun localized(context: Context, configuration: Configuration, locale: Locale): Context =
        context.createConfigurationContext(Configuration(configuration).apply {
            setLocale(locale)
            setLayoutDirection(locale)
        })

    fun wrap(context: Context): Context = locale(read(context))?.let {
        localized(context, context.resources.configuration, it)
    } ?: context
}
