using UnityEngine;
using WPM;

namespace XRNewsGlobe.News
{
    [RequireComponent(typeof(NewsClient))]
    public class GlobeNewsBridge : MonoBehaviour
    {
        [Tooltip("The WorldMapGlobe in the scene. If left empty, we'll try to find it automatically.")]
        public WorldMapGlobe globe;

        [Tooltip("How many headlines to print to the Console per click.")]
        [Range(1, 10)]
        public int headlinesToLog = 5;

        [Tooltip("Optional spatial audio component. If assigned, the top headline will be read aloud from the country's position on the globe.")]
        public SpatialNewsAudio spatialAudio;

        private NewsClient client;
        private string lastHandledCountry;

        private void Awake()
        {
            client = GetComponent<NewsClient>();
            if (globe == null)
            {
                globe = FindAnyObjectByType<WorldMapGlobe>();
            }
            if (spatialAudio == null)
            {
                spatialAudio = FindAnyObjectByType<SpatialNewsAudio>();
            }
        }

        private void Update()
        {
            if (globe == null || globe.input == null) return;
            if (!globe.input.GetMouseButtonUp(0)) return;
            if (globe.hasDragged) return;

            // Only count as a country click if the cursor is actually over a country.
            Country hovered = globe.countryHighlighted;
            if (hovered == null) return;
            if (hovered.name == lastHandledCountry) return;

            lastHandledCountry = hovered.name;
            HandleCountryClick(hovered.name);
        }

        private void HandleCountryClick(string countryName)
        {
            if (!CountryCodeMap.TryGet(countryName, out var lookup))
            {
                Debug.Log($"[GlobeNewsBridge] '{countryName}' is not supported by GNews (30-country list). No fetch performed.");
                return;
            }

            Debug.Log($"[GlobeNewsBridge] Click: {countryName} -> {lookup.isoCode}/{lookup.languageCode}. Fetching...");

            client.FetchHeadlines(lookup.isoCode, lookup.languageCode,
                response =>
                {
                    int available = response.articles?.Length ?? 0;
                    int limit = Mathf.Min(headlinesToLog, available);
                    Debug.Log($"[GlobeNewsBridge] {countryName}: {response.totalResults} results. Top {limit}:");
                    for (int i = 0; i < limit; i++)
                    {
                        Debug.Log($"  {i + 1}. {response.articles[i].title}");
                    }

                    if (spatialAudio != null && available > 0)
                    {
                        string topTitle = response.articles[0].title;
                        if (!string.IsNullOrWhiteSpace(topTitle))
                        {
                            spatialAudio.PlayHeadline(topTitle, countryName);
                        }
                    }
                },
                error => Debug.LogError($"[GlobeNewsBridge] {countryName}: {error}"));
        }
    }
}
