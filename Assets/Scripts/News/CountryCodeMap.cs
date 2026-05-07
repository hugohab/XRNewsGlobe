using System.Collections.Generic;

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
        private static readonly Dictionary<string, CountryLookup> Map = new Dictionary<string, CountryLookup>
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

        public static bool TryGet(string globeCountryName, out CountryLookup lookup)
        {
            return Map.TryGetValue(globeCountryName, out lookup);
        }
    }
}
