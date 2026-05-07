using UnityEngine;

namespace XRNewsGlobe.News
{
    [RequireComponent(typeof(NewsClient))]
    public class NewsDemo : MonoBehaviour
    {
        [Tooltip("ISO 2-letter country code (e.g. us, gb, de, jp).")]
        public string countryCode = "us";

        [Tooltip("ISO 2-letter language code (e.g. en, de, ja, fr). GNews filters by country AND language.")]
        public string languageCode = "en";

        private NewsClient client;

        private void Awake()
        {
            client = GetComponent<NewsClient>();
        }

        private void Start()
        {
            Fetch();
        }

        [ContextMenu("Fetch Headlines")]
        public void Fetch()
        {
            client.FetchHeadlines(countryCode, languageCode,
                response =>
                {
                    Debug.Log($"[NewsDemo] {response.totalResults} results for '{countryCode}' ({languageCode}). First {Mathf.Min(5, response.articles?.Length ?? 0)}:");
                    if (response.articles == null) return;
                    int limit = Mathf.Min(5, response.articles.Length);
                    for (int i = 0; i < limit; i++)
                    {
                        Debug.Log($"  {i + 1}. {response.articles[i].title}");
                    }
                },
                error => Debug.LogError($"[NewsDemo] {error}"));
        }
    }
}
