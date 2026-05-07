using UnityEngine;
using WPM;

namespace XRNewsGlobe.News
{
    public class CountrySelector : MonoBehaviour
    {
        [Tooltip("The WorldMapGlobe in the scene. If left empty, will be located automatically.")]
        public WorldMapGlobe globe;

        [Tooltip("Transform that defines the controller ray (position = origin, forward = direction). " +
                 "Drag the XR Ray Interactor's Ray Origin Transform here, or the controller transform itself.")]
        public Transform rayOrigin;

        [Tooltip("Max ray distance in world units.")]
        public float maxRayDistance = 100f;

        [Tooltip("NewsManager used to fetch headlines. Defaults to NewsManager.Instance.")]
        public NewsManager newsManager;

        [Tooltip("UI panel that displays the headlines.")]
        public HeadlineUI headlineUI;

        [Tooltip("Seconds the ray must rest on the same country before fetching.")]
        public float dwellSeconds = 1.5f;

        [Tooltip("If true, looking away clears the active selection so the next dwell fires again.")]
        public bool clearOnLookAway = true;

        public string CurrentCountryName { get; private set; }

        private int hoveredCountryIndex = -1;
        private float dwellElapsed;
        private int firedCountryIndex = -1;

        private void Awake()
        {
            if (globe == null) globe = FindAnyObjectByType<WorldMapGlobe>();
            if (rayOrigin == null) rayOrigin = transform;
            if (newsManager == null) newsManager = NewsManager.Instance;
        }

        private void Update()
        {
            if (newsManager == null) newsManager = NewsManager.Instance;
            if (globe == null || rayOrigin == null) return;

            Ray ray = new Ray(rayOrigin.position, rayOrigin.forward);
            int countryIdx = -1;
            int regionIdx = -1;

            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance) && hit.collider.gameObject == globe.gameObject)
            {
                globe.GetCountryIndex(ray, out countryIdx, out regionIdx);
            }

            if (countryIdx < 0)
            {
                if (clearOnLookAway && hoveredCountryIndex >= 0)
                {
                    hoveredCountryIndex = -1;
                    dwellElapsed = 0f;
                    firedCountryIndex = -1;
                }
                return;
            }

            if (countryIdx != hoveredCountryIndex)
            {
                hoveredCountryIndex = countryIdx;
                dwellElapsed = 0f;
                return;
            }

            if (countryIdx == firedCountryIndex) return;

            dwellElapsed += Time.deltaTime;
            if (dwellElapsed < dwellSeconds) return;

            firedCountryIndex = countryIdx;
            FireSelection(countryIdx);
        }

        private void FireSelection(int countryIndex)
        {
            Country country = globe.countries[countryIndex];
            CurrentCountryName = country.name;

            Vector3 anchorWorld = globe.transform.TransformPoint(country.center);

            if (!CountryCodeMap.TryGet(country.name, out var lookup))
            {
                Debug.Log($"[CountrySelector] '{country.name}' is not in the supported list. Skipping fetch.");
                if (headlineUI != null) headlineUI.ShowUnsupported(country.name, anchorWorld);
                return;
            }

            if (headlineUI != null) headlineUI.ShowLoading(country.name, anchorWorld);

            if (newsManager == null)
            {
                Debug.LogError("[CountrySelector] NewsManager not found in scene.");
                return;
            }

            string fetchedFor = country.name;
            newsManager.GetTopHeadlines(
                lookup.isoCode,
                titles =>
                {
                    if (headlineUI != null) headlineUI.ShowHeadlines(fetchedFor, titles, anchorWorld);
                },
                error =>
                {
                    Debug.LogError($"[CountrySelector] {fetchedFor}: {error}");
                    if (headlineUI != null) headlineUI.ShowError(fetchedFor, error, anchorWorld);
                });
        }
    }
}
