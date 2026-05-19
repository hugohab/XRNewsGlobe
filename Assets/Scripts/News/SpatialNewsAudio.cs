using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using WPM;
using XRNewsGlobe.Util;

namespace XRNewsGlobe.News
{
    /// <summary>
    /// Fetches a TTS clip for a headline from the backend and plays it from a 3D
    /// <see cref="AudioSource"/> positioned at the selected country's location on
    /// the globe. The AudioSource is parented to the globe so rotating the globe
    /// rotates the sound source with it.
    /// </summary>
    public class SpatialNewsAudio : MonoBehaviour
    {
        [Header("Backend")]
        [Tooltip("Base URL of the Node.js proxy (no trailing slash). Must match NewsClient.")]
        public string backendUrl = "http://localhost:3001";

        [Tooltip("Request timeout in seconds. Full-article TTS can take 15-25s on OpenAI for a 4000-char input plus the download, so keep this generous.")]
        public int timeoutSeconds = 45;

        [Header("Globe")]
        [Tooltip("The WorldMapGlobe in the scene. If left empty, we'll try to find it automatically.")]
        public WorldMapGlobe globe;

        [Tooltip("Local-space radius of the globe sphere. WPMapGlobeEditionLite uses a unit sphere scaled to ~0.5 by default.")]
        public float globeLocalRadius = GlobeGeoUtils.DefaultLocalRadius;

        [Tooltip("Optional offset above the surface (in globe local units) so the audio source sits slightly above the country.")]
        public float surfaceOffset = 0.01f;

        [Header("Audio")]
        [Tooltip("Optional pre-configured AudioSource. If null, one is created as a child of the globe at runtime.")]
        public AudioSource audioSource;

        [Range(0f, 1f)]
        [Tooltip("0 = 2D, 1 = fully 3D spatialised. For VR you want 1.0.")]
        public float spatialBlend = 1.0f;

        [Tooltip("Minimum distance for the 3D rolloff curve. Within this radius the source plays at full volume; raise it if the audio sounds too quiet at the player's position.")]
        public float minDistance = 1.5f;

        [Tooltip("Maximum distance for the 3D rolloff curve.")]
        public float maxDistance = 20.0f;

        [Range(0f, 1f)]
        public float volume = 1.0f;

        [Header("Speech")]
        [Tooltip("Prefix spoken before the headline. e.g. 'Germany:' will be prepended on PlayHeadline calls that pass a country name.")]
        public bool announceCountryName = true;

        [Tooltip("Target chunk size in characters. Each TTS request is one chunk; chunks always end at a sentence boundary, so actual length varies. Set to 0 to send the whole text in one request (risk of timeout).")]
        public int maxCharsPerRequest = 200;

        private Coroutine activeRoutine;

        private void Awake()
        {
            if (globe == null)
            {
                globe = FindAnyObjectByType<WorldMapGlobe>();
            }
            EnsureAudioSource();
        }

        private void EnsureAudioSource()
        {
            if (audioSource != null) return;

            Transform parent = globe != null ? globe.transform : transform;
            GameObject go = new GameObject("SpatialNewsAudio_Source");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            audioSource = go.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = false;
        }

        private void ApplyAudioSourceSettings()
        {
            if (audioSource == null) return;
            audioSource.spatialBlend = spatialBlend;
            audioSource.rolloffMode = AudioRolloffMode.Logarithmic;
            audioSource.minDistance = minDistance;
            audioSource.maxDistance = maxDistance;
            audioSource.dopplerLevel = 0f;
            audioSource.spread = 0f;
            audioSource.volume = volume;
        }

        /// <summary>
        /// Plays the headline from the given country's location on the globe.
        /// </summary>
        /// <param name="headline">Text to synthesise and speak.</param>
        /// <param name="countryName">Used to look up the country's centre on the globe (and optionally prefixed to the speech).</param>
        public void PlayHeadline(string headline, string countryName)
        {
            if (string.IsNullOrWhiteSpace(headline))
            {
                Debug.LogWarning("[SpatialNewsAudio] PlayHeadline called with empty headline.");
                return;
            }
            if (globe == null)
            {
                Debug.LogWarning("[SpatialNewsAudio] No globe assigned.");
                return;
            }

            int idx = globe.GetCountryIndex(countryName);
            if (idx < 0)
            {
                Debug.LogWarning($"[SpatialNewsAudio] Country '{countryName}' not found on globe; playing from globe centre.");
                PlayAtLocal(headline, countryName, Vector3.zero);
                return;
            }

            Country c = globe.countries[idx];
            Vector3 local = c.center.normalized * (globeLocalRadius + surfaceOffset);
            PlayAtLocal(headline, countryName, local);
        }

        /// <summary>
        /// Plays the headline at a specific lat/lon on the globe (degrees).
        /// </summary>
        public void PlayHeadlineAtLatLon(string headline, string countryName, float latDeg, float lonDeg)
        {
            if (string.IsNullOrWhiteSpace(headline)) return;
            Vector3 local = GlobeGeoUtils.LatLonToLocal(latDeg, lonDeg, globeLocalRadius + surfaceOffset);
            PlayAtLocal(headline, countryName, local);
        }

        private void PlayAtLocal(string headline, string countryName, Vector3 globeLocalPos)
        {
            EnsureAudioSource();
            ApplyAudioSourceSettings();

            // Parent under globe so rotation follows it. SetParent first (without re-keeping
            // world pose), then assign local position.
            if (globe != null && audioSource.transform.parent != globe.transform)
            {
                audioSource.transform.SetParent(globe.transform, false);
            }
            audioSource.transform.localPosition = globeLocalPos;

            // Stop anything currently playing.
            if (activeRoutine != null) StopCoroutine(activeRoutine);
            if (audioSource.isPlaying) audioSource.Stop();

            string toSpeak = (announceCountryName && !string.IsNullOrWhiteSpace(countryName))
                ? $"{countryName}. {headline}"
                : headline;

            activeRoutine = StartCoroutine(FetchAndPlayRoutine(toSpeak));
        }

        /// <summary>Stops any active TTS playback and aborts any in-flight fetch.</summary>
        public void Stop()
        {
            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }
            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.Stop();
            }
        }

        [Serializable]
        private class TtsRequestBody
        {
            public string text;
        }

        private IEnumerator FetchAndPlayRoutine(string text)
        {
            List<string> chunks = (maxCharsPerRequest > 0)
                ? SplitIntoSentenceChunks(text, maxCharsPerRequest)
                : new List<string> { text };

            for (int i = 0; i < chunks.Count; i++)
            {
                AudioClip clip = null;
                yield return FetchChunk(chunks[i], result => clip = result);

                if (clip == null)
                {
                    // FetchChunk already logged the reason. Abort the rest of the article.
                    activeRoutine = null;
                    yield break;
                }

                audioSource.clip = clip;
                audioSource.Play();

                // Wait for this chunk to finish before requesting the next one. If
                // something externally stops the source, bail out.
                while (audioSource.isPlaying)
                {
                    yield return null;
                }
            }

            activeRoutine = null;
        }

        private IEnumerator FetchChunk(string text, Action<AudioClip> onDone)
        {
            string url = $"{backendUrl}/tts";
            string json = JsonUtility.ToJson(new TtsRequestBody { text = text });
            byte[] bodyBytes = Encoding.UTF8.GetBytes(json);

            // Article bodies can be a few thousand characters — way over the safe
            // URL-length limit for a GET ?text=... call. POST the text as JSON so
            // proxies / load balancers don't reject it.
            using (UnityWebRequest req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(bodyBytes) { contentType = "application/json" };
                DownloadHandlerAudioClip dh = new DownloadHandlerAudioClip(url, AudioType.MPEG);
                // Force the whole MP3 to download before the clip is returned. Without
                // this the AudioClip streams from the request's download handler, which
                // gets disposed when this `using` block ends — cutting playback short
                // and breaking subsequent clips.
                dh.streamAudio = false;
                req.downloadHandler = dh;
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = timeoutSeconds;
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[SpatialNewsAudio] TTS fetch failed ({req.responseCode}): {req.error}");
                    onDone(null);
                    yield break;
                }

                AudioClip clip = null;
                try
                {
                    clip = DownloadHandlerAudioClip.GetContent(req);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[SpatialNewsAudio] Could not decode TTS audio: {e.Message}");
                    onDone(null);
                    yield break;
                }

                if (clip == null || clip.length <= 0f)
                {
                    Debug.LogWarning("[SpatialNewsAudio] TTS returned empty clip.");
                    onDone(null);
                    yield break;
                }

                onDone(clip);
            }
        }

        /// <summary>
        /// Splits <paramref name="text"/> into chunks roughly the size of
        /// <paramref name="target"/> characters, always ending at the close of a
        /// sentence (after '.', '!' or '?'). Chunks may exceed the target slightly
        /// if a single sentence is longer than the target — we never split mid-
        /// sentence because TTS pacing would sound wrong.
        /// </summary>
        private static List<string> SplitIntoSentenceChunks(string text, int target)
        {
            var chunks = new List<string>();
            if (string.IsNullOrEmpty(text)) return chunks;

            // First, split into sentences keeping their terminating punctuation.
            var sentences = new List<string>();
            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '.' || c == '!' || c == '?')
                {
                    int end = i + 1;
                    // Absorb trailing whitespace into this sentence so the next
                    // one starts at its first non-space char.
                    while (end < text.Length && char.IsWhiteSpace(text[end])) end++;
                    sentences.Add(text.Substring(start, end - start));
                    start = end;
                    i = end - 1;
                }
            }
            if (start < text.Length)
            {
                // Trailing text without a terminator — treat it as a final sentence.
                sentences.Add(text.Substring(start));
            }

            var current = new StringBuilder();
            foreach (var s in sentences)
            {
                // If appending would push us past the target and we already have
                // something queued, flush first.
                if (current.Length > 0 && current.Length + s.Length > target)
                {
                    chunks.Add(current.ToString().TrimEnd());
                    current.Clear();
                }
                current.Append(s);
            }
            if (current.Length > 0)
            {
                chunks.Add(current.ToString().TrimEnd());
            }
            return chunks;
        }
    }
}
