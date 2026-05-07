using System.Collections.Generic;
using UnityEngine;

namespace XRNewsGlobe.News
{
    public struct CountryLookup
    {
        public string isoCode;
        public string languageCode;

        public CountryLookup(string iso, string lang)
        {
            isoCode = iso;
            languageCode = lang;
        }
    }

    public static class CountryCodeMap
    {
        private const string ResourcePath = "CountryCodeTable";

        private static Dictionary<string, CountryLookup> _map;

        private static Dictionary<string, CountryLookup> Map
        {
            get
            {
                if (_map != null) return _map;
                _map = LoadFromAsset() ?? BuildDefaults();
                return _map;
            }
        }

        public static bool TryGet(string globeCountryName, out CountryLookup lookup)
        {
            return Map.TryGetValue(globeCountryName, out lookup);
        }

        /// <summary>
        /// Force a reload from the CountryCodeTable asset. Call after editing the asset at runtime.
        /// </summary>
        public static void Reload() => _map = null;

        public static int Count => Map.Count;

        private static Dictionary<string, CountryLookup> LoadFromAsset()
        {
            var table = Resources.Load<CountryCodeTable>(ResourcePath);
            if (table == null || table.entries == null || table.entries.Length == 0) return null;

            var dict = new Dictionary<string, CountryLookup>();
            for (int i = 0; i < table.entries.Length; i++)
            {
                var e = table.entries[i];
                if (e == null || string.IsNullOrWhiteSpace(e.globeCountryName) || string.IsNullOrWhiteSpace(e.isoCode))
                    continue;
                string lang = string.IsNullOrWhiteSpace(e.languageCode) ? "en" : e.languageCode;
                dict[e.globeCountryName] = new CountryLookup(e.isoCode, lang);
            }
            return dict;
        }

        private static Dictionary<string, CountryLookup> BuildDefaults()
        {
            return new Dictionary<string, CountryLookup>
            {
                { "Australia",                 new CountryLookup("au", "en") },
                { "Brazil",                    new CountryLookup("br", "pt") },
                { "Canada",                    new CountryLookup("ca", "en") },
                { "China",                     new CountryLookup("cn", "zh") },
                { "Egypt",                     new CountryLookup("eg", "ar") },
                { "France",                    new CountryLookup("fr", "fr") },
                { "Germany",                   new CountryLookup("de", "de") },
                { "Greece",                    new CountryLookup("gr", "el") },
                { "India",                     new CountryLookup("in", "en") },
                { "Ireland",                   new CountryLookup("ie", "en") },
                { "Israel",                    new CountryLookup("il", "he") },
                { "Italy",                     new CountryLookup("it", "it") },
                { "Japan",                     new CountryLookup("jp", "ja") },
                { "Netherlands",               new CountryLookup("nl", "nl") },
                { "Norway",                    new CountryLookup("no", "no") },
                { "Pakistan",                  new CountryLookup("pk", "en") },
                { "Peru",                      new CountryLookup("pe", "es") },
                { "Philippines",               new CountryLookup("ph", "en") },
                { "Portugal",                  new CountryLookup("pt", "pt") },
                { "Romania",                   new CountryLookup("ro", "ro") },
                { "Russia",                    new CountryLookup("ru", "ru") },
                { "Spain",                     new CountryLookup("es", "es") },
                { "Sweden",                    new CountryLookup("se", "sv") },
                { "Switzerland",               new CountryLookup("ch", "de") },
                { "Ukraine",                   new CountryLookup("ua", "uk") },
                { "United Kingdom",            new CountryLookup("gb", "en") },
                { "United States of America",  new CountryLookup("us", "en") },
            };
        }
    }
}
