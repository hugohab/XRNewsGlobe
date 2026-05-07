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
        [Range(1, 10)] public int headlineCount = 3;

        [Tooltip("Cache lifetime in minutes per country.")]
        public float cacheMinutes = 15f;

        private class CacheEntry
        {
            public DateTime fetchedAt;
            public List<string> titles;
        }

        private readonly Dictionary<string, CacheEntry> cache = new Dictionary<string, CacheEntry>();
        private readonly Dictionary<string, List<PendingRequest>> inFlight = new Dictionary<string, List<PendingRequest>>();

        private struct PendingRequest
        {
            public Action<List<string>> onSuccess;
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
                    onSuccess?.Invoke(new List<string>(entry.titles));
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

                var titles = new List<string>();
                int limit = Mathf.Min(headlineCount, parsed.articles?.Length ?? 0);
                for (int i = 0; i < limit; i++)
                {
                    string t = parsed.articles[i]?.title;
                    if (!string.IsNullOrWhiteSpace(t)) titles.Add(t);
                }

                cache[countryCode] = new CacheEntry { fetchedAt = DateTime.UtcNow, titles = titles };
                DispatchSuccess(countryCode, titles);
            }
        }

        private void DispatchSuccess(string key, List<string> titles)
        {
            if (!inFlight.TryGetValue(key, out var waiters)) return;
            inFlight.Remove(key);
            foreach (var w in waiters) w.onSuccess?.Invoke(new List<string>(titles));
        }

        private void DispatchError(string key, string error)
        {
            if (!inFlight.TryGetValue(key, out var waiters)) return;
            inFlight.Remove(key);
            foreach (var w in waiters) w.onError?.Invoke(error);
        }

        public void ClearCache() => cache.Clear();
    }
}
