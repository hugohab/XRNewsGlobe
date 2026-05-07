using System;
using UnityEngine;

namespace XRNewsGlobe.News
{
    [CreateAssetMenu(fileName = "CountryCodeTable", menuName = "XR News Globe/Country Code Table")]
    public class CountryCodeTable : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            [Tooltip("The exact country name as reported by WorldMapGlobe (e.g., 'United States of America').")]
            public string globeCountryName;

            [Tooltip("Two-letter ISO country code accepted by the proxy (e.g., 'us').")]
            public string isoCode;

            [Tooltip("Optional language hint (e.g., 'en'). Currently informational only.")]
            public string languageCode = "en";
        }

        [Tooltip("One row per supported country. Add or remove rows freely; CountryCodeMap.Reload() will pick up changes at runtime.")]
        public Entry[] entries;
    }
}
