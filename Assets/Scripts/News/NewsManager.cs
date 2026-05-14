using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace XRNewsGlobe.News
{
    public class NewsManager : MonoBehaviour
    {
        public static NewsManager Instance { get; private set; }

        [Tooltip("Base URL of the deployed proxy (no trailing slash).")]
        public string baseUrl = "https://xrnewsglobe.onrender.com";

        [Tooltip("Request timeout in seconds.")]
        public int timeoutSeconds = 15;

        [Tooltip("How many headlines to return.")]
        [Range(1, 10)] public int headlineCount = 1;

        [Tooltip("Cache lifetime in minutes per country.")]
        public float cacheMinutes = 15f;

        private class CacheEntry
        {
            public DateTime fetchedAt;
            public List<HeadlineEntry> entries;
        }

        private readonly Dictionary<string, CacheEntry> cache = new Dictionary<string, CacheEntry>();
        private readonly Dictionary<string, List<PendingRequest>> inFlight = new Dictionary<string, List<PendingRequest>>();

        private struct PendingRequest
        {
            public Action<List<HeadlineEntry>> onSuccess;
            public Action<string> onError;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void GetTopHeadlines(string countryCode, Action<List<string>> onSuccess, Action<string> onError)
        {
            GetTopArticles(
                countryCode,
                entries =>
                {
                    var titles = new List<string>(entries.Count);
                    for (int i = 0; i < entries.Count; i++) titles.Add(entries[i].title);
                    onSuccess?.Invoke(titles);
                },
                onError);
        }

        public void GetTopArticles(string countryCode, Action<List<HeadlineEntry>> onSuccess, Action<string> onError)
        {
            if (string.IsNullOrWhiteSpace(countryCode))
            {
                onError?.Invoke("Country code is empty.");
                return;
            }

            string key = countryCode.Trim().ToLowerInvariant();

            if (cache.TryGetValue(key, out var entry))
            {
                if ((DateTime.UtcNow - entry.fetchedAt).TotalMinutes < cacheMinutes)
                {
                    onSuccess?.Invoke(new List<HeadlineEntry>(entry.entries));
                    return;
                }
                cache.Remove(key);
            }

            var pending = new PendingRequest { onSuccess = onSuccess, onError = onError };
            if (inFlight.TryGetValue(key, out var waiters))
            {
                waiters.Add(pending);
                return;
            }
            inFlight[key] = new List<PendingRequest> { pending };
            StartCoroutine(FetchRoutine(key));
        }

        private IEnumerator FetchRoutine(string countryCode)
        {
            string url = $"{baseUrl}/news?country={UnityWebRequest.EscapeURL(countryCode)}";

            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = timeoutSeconds;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    DispatchError(countryCode, $"Request failed ({request.responseCode}): {request.error}");
                    yield break;
                }

                NewsResponse parsed;
                try
                {
                    parsed = JsonUtility.FromJson<NewsResponse>(request.downloadHandler.text);
                }
                catch (Exception e)
                {
                    DispatchError(countryCode, $"JSON parse error: {e.Message}");
                    yield break;
                }

                if (parsed == null || parsed.status != "ok")
                {
                    string msg = parsed != null && !string.IsNullOrEmpty(parsed.message)
                        ? parsed.message
                        : "Unknown upstream error";
                    DispatchError(countryCode, $"Proxy error: {msg}");
                    yield break;
                }

                var entries = new List<HeadlineEntry>();
                int limit = Mathf.Min(headlineCount, parsed.articles?.Length ?? 0);
                for (int i = 0; i < limit; i++)
                {
                    var article = parsed.articles[i];
                    if (article == null || string.IsNullOrWhiteSpace(article.title)) continue;
                    entries.Add(new HeadlineEntry(article.title, BuildBody(article), article.url));
                }

                cache[countryCode] = new CacheEntry { fetchedAt = DateTime.UtcNow, entries = entries };
                DispatchSuccess(countryCode, entries);
            }
        }

        private void DispatchSuccess(string key, List<HeadlineEntry> entries)
        {
            if (!inFlight.TryGetValue(key, out var waiters)) return;
            inFlight.Remove(key);
            foreach (var w in waiters) w.onSuccess?.Invoke(new List<HeadlineEntry>(entries));
        }

        private void DispatchError(string key, string error)
        {
            if (!inFlight.TryGetValue(key, out var waiters)) return;
            inFlight.Remove(key);
            foreach (var w in waiters) w.onError?.Invoke(error);
        }

        public void ClearCache() => cache.Clear();

        public void GetArticle(string articleUrl, Action<ArticleExtract> onSuccess, Action<string> onError)
        {
            if (string.IsNullOrWhiteSpace(articleUrl))
            {
                onError?.Invoke("Article URL is empty.");
                return;
            }
            StartCoroutine(FetchArticleRoutine(articleUrl, onSuccess, onError));
        }

        private IEnumerator FetchArticleRoutine(string articleUrl, Action<ArticleExtract> onSuccess, Action<string> onError)
        {
            string url = $"{baseUrl}/article?url={UnityWebRequest.EscapeURL(articleUrl)}";
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = timeoutSeconds;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    onError?.Invoke($"Request failed ({request.responseCode}): {request.error}");
                    yield break;
                }

                ArticleExtract parsed;
                try
                {
                    parsed = JsonUtility.FromJson<ArticleExtract>(request.downloadHandler.text);
                }
                catch (Exception e)
                {
                    onError?.Invoke($"JSON parse error: {e.Message}");
                    yield break;
                }

                if (parsed == null || string.IsNullOrWhiteSpace(parsed.textContent))
                {
                    onError?.Invoke("Empty article body.");
                    yield break;
                }
                onSuccess?.Invoke(parsed);
            }
        }

        private static readonly System.Text.RegularExpressions.Regex TruncationMarker =
            new System.Text.RegularExpressions.Regex(@"\s*\[\+\d+\s*chars\]\s*$");

        private static string BuildBody(Article article)
        {
            string description = article.description?.Trim();
            string content = article.content?.Trim();
            if (!string.IsNullOrEmpty(content)) content = TruncationMarker.Replace(content, string.Empty).Trim();

            if (string.IsNullOrEmpty(description)) return content ?? string.Empty;
            if (string.IsNullOrEmpty(content)) return description;
            if (content.StartsWith(description, StringComparison.Ordinal)) return content;
            return $"{description}\n\n{content}";
        }
    }
}
