using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace XRNewsGlobe.News
{
    public class NewsClient : MonoBehaviour
    {
        [Tooltip("Base URL of the Node.js proxy (no trailing slash).")]
        public string baseUrl = "http://localhost:3001";

        [Tooltip("Request timeout in seconds.")]
        public int timeoutSeconds = 10;

        public void FetchHeadlines(string countryCode, Action<NewsResponse> onSuccess, Action<string> onError)
        {
            FetchHeadlines(countryCode, "en", onSuccess, onError);
        }

        public void FetchHeadlines(string countryCode, string languageCode, Action<NewsResponse> onSuccess, Action<string> onError)
        {
            StartCoroutine(FetchHeadlinesRoutine(countryCode, languageCode, onSuccess, onError));
        }

        private IEnumerator FetchHeadlinesRoutine(string countryCode, string languageCode, Action<NewsResponse> onSuccess, Action<string> onError)
        {
            string country = string.IsNullOrWhiteSpace(countryCode) ? "us" : countryCode.ToLowerInvariant();
            string lang = string.IsNullOrWhiteSpace(languageCode) ? "en" : languageCode.ToLowerInvariant();
            string url = $"{baseUrl}/news?country={UnityWebRequest.EscapeURL(country)}&lang={UnityWebRequest.EscapeURL(lang)}";

            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = timeoutSeconds;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    onError?.Invoke($"Request failed ({request.responseCode}): {request.error}");
                    yield break;
                }

                NewsResponse parsed;
                try
                {
                    parsed = JsonUtility.FromJson<NewsResponse>(request.downloadHandler.text);
                }
                catch (Exception e)
                {
                    onError?.Invoke($"JSON parse error: {e.Message}");
                    yield break;
                }

                if (parsed == null || parsed.status != "ok")
                {
                    string msg = parsed != null && !string.IsNullOrEmpty(parsed.message)
                        ? parsed.message
                        : "Unknown upstream error";
                    onError?.Invoke($"NewsAPI error: {msg}");
                    yield break;
                }

                onSuccess?.Invoke(parsed);
            }
        }
    }
}
