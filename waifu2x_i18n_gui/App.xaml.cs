using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using UserSettings = waifu2x_ncnn_vulkan_gui.Properties.Settings;

namespace waifu2x_ncnn_vulkan_gui
{
    public partial class App : Application
    {
        public const string AutomaticLanguage = "auto";
        private const string FallbackLanguage = "en-US";
        public static string ResourcesDirectory { get; } = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources");
        public static string LanguagesDirectory { get; } = Path.Combine(ResourcesDirectory, "languages");
        public static string EnginesDirectory { get; } = Path.Combine(ResourcesDirectory, "engines");
        public static App Instance { get; private set; }
        public event EventHandler LangChangedEvent;
        public event EventHandler ThemeChanged;

        public IReadOnlyList<CultureInfo> AvailableLanguages { get; }
        public CultureInfo WindowsDisplayLanguage { get; }
        public string EffectiveLanguage { get; private set; }
        private ResourceDictionary activeTranslation;
        private ResourceDictionary darkTheme;
        public bool DarkThemeActive => darkTheme != null;

        public App()
        {
            Instance = this;
            WindowsDisplayLanguage = CultureInfo.CurrentUICulture;
            AvailableLanguages = LoadAvailableLanguages().OrderBy(culture => culture.NativeName, StringComparer.CurrentCulture).ToArray();
            string fallback = LanguageFile(FallbackLanguage);
            if (File.Exists(fallback))
                Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri(fallback) });
            SwitchLanguage(UserSettings.Default.ui_language);
            ApplyTheme();
            SystemParameters.StaticPropertyChanged += OnSystemAppearanceChanged;
            Exit += (_, __) => SystemParameters.StaticPropertyChanged -= OnSystemAppearanceChanged;
        }

        private void OnSystemAppearanceChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SystemParameters.HighContrast))
                Dispatcher.BeginInvoke(new Action(ApplyTheme));
        }

        public void ApplyTheme()
        {
            bool useDark = UserSettings.Default.ui_theme == "dark" && !SystemParameters.HighContrast;
            if (useDark == DarkThemeActive)
                return;
            if (useDark)
            {
                darkTheme = new ResourceDictionary { Source = new Uri("/waifu2x;component/DarkTheme.xaml", UriKind.Relative) };
                darkTheme[SystemColors.ControlBrushKey] = darkTheme["Canvas"];
                darkTheme[SystemColors.ControlDarkBrushKey] = darkTheme["Divider"];
                darkTheme[SystemColors.WindowBrushKey] = darkTheme["Panel"];
                darkTheme[SystemColors.WindowTextBrushKey] = darkTheme["Text"];
                darkTheme[SystemColors.ControlTextBrushKey] = darkTheme["Text"];
                darkTheme[SystemColors.GrayTextBrushKey] = darkTheme["DisabledText"];
                darkTheme[SystemColors.HighlightBrushKey] = darkTheme["Selected"];
                darkTheme[SystemColors.HighlightTextBrushKey] = darkTheme["Text"];
                darkTheme[SystemColors.HotTrackBrushKey] = darkTheme["Accent"];
                Resources.MergedDictionaries.Add(darkTheme);
            }
            else
            {
                Resources.MergedDictionaries.Remove(darkTheme);
                darkTheme = null;
            }
            ThemeChanged?.Invoke(this, EventArgs.Empty);
        }

        private static IEnumerable<CultureInfo> LoadAvailableLanguages()
        {
            if (!Directory.Exists(LanguagesDirectory))
                yield break;

            foreach (string file in Directory.EnumerateFiles(LanguagesDirectory, "UILang.*.xaml"))
            {
                string code = Path.GetFileNameWithoutExtension(file).Substring("UILang.".Length);
                CultureInfo culture;
                try { culture = CultureInfo.GetCultureInfo(code); }
                catch (CultureNotFoundException) { continue; }
                yield return culture;
            }
        }

        public void SwitchLanguage(string choice)
        {
            var manual = AvailableLanguages.FirstOrDefault(culture => string.Equals(culture.Name, choice, StringComparison.OrdinalIgnoreCase));
            string language = manual?.Name ?? ResolveDisplayLanguage(WindowsDisplayLanguage, AvailableLanguages);
            if (EffectiveLanguage == language)
                return;

            ResourceDictionary translation = null;
            if (language != FallbackLanguage)
                translation = new ResourceDictionary { Source = new Uri(LanguageFile(language)) };
            if (activeTranslation != null)
                Resources.MergedDictionaries.Remove(activeTranslation);
            if (translation != null)
                Resources.MergedDictionaries.Add(translation);
            activeTranslation = translation;
            EffectiveLanguage = language;
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            LangChangedEvent?.Invoke(this, EventArgs.Empty);
        }

        private static string ResolveDisplayLanguage(CultureInfo windowsLanguage, IReadOnlyList<CultureInfo> languages)
        {
            for (CultureInfo requested = windowsLanguage; requested.Name.Length > 0; requested = requested.Parent)
            {
                var exact = languages.FirstOrDefault(culture => culture.Name == requested.Name);
                if (exact != null)
                    return exact.Name;
                var sameLanguage = languages.FirstOrDefault(culture => culture.Parent.Name == requested.Name);
                if (sameLanguage != null)
                    return sameLanguage.Name;
            }
            return FallbackLanguage;
        }

        private static string LanguageFile(string code)
        {
            return Path.Combine(LanguagesDirectory, "UILang." + code + ".xaml");
        }
    }
}
