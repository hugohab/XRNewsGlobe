using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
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

        [Range(1f, 8f)]
        [Tooltip("Multiplier applied directly to the TTS audio samples before playback. AudioSource.volume is hard-capped at 1, so this is the only way to make the clip itself louder. Anything above ~3 will start to clip/distort the loudest peaks.")]
        public float volumeBoost = 2.0f;

        [Tooltip("Route the source through the project's Spatializer Plugin (e.g. Meta XR Audio) for true HRTF rendering. Project Settings > Audio > Spatializer Plugin must be set, otherwise this flag has no effect.")]
        public bool useHrtfSpatializer = true;

        [Header("Speech")]
        [Tooltip("Master enable. When false, PlayHeadline / PlayHeadlineAtLatLon do nothing. Toggle this with ToggleEnabled() from a UI button to mute the narrator.")]
        public bool ttsEnabled = true;

        [Tooltip("Prefix spoken before the headline. e.g. 'Germany:' will be prepended on PlayHeadline calls that pass a country name.")]
        public bool announceCountryName = true;

        [Tooltip("Target chunk size in characters. Each TTS request is one chunk; chunks always end at a sentence boundary, so actual length varies. Set to 0 to send the whole text in one request (risk of timeout).")]
        public int maxCharsPerRequest = 200;

        [Header("Sentiment Ping")]
        [Tooltip("Non-spatial AudioSource that plays a short ping before TTS starts. Its pitch is set from the headline's sentiment (positive → high, neutral → medium, negative → low).")]
        public AudioSource pingAudioSource;

        [Tooltip("Pitch applied to the ping when the headline is classified as positive.")]
        public float positivePitch = 1.5f;

        [Tooltip("Pitch applied to the ping when the headline is classified as neutral, or when sentiment classification fails/times out.")]
        public float neutralPitch = 1.0f;

        [Tooltip("Pitch applied to the ping when the headline is classified as negative.")]
        public float negativePitch = 0.6f;

        [Tooltip("Max seconds to wait for the sentiment API before defaulting to neutral pitch and continuing.")]
        public float sentimentTimeoutSeconds = 4f;

        [Header("Loading Sound")]
        [Tooltip("Looping clip played from the country's spatial AudioSource while news is being fetched (headlines + article). Stops when the article body is ready, just before the sentiment ping + TTS.")]
        public AudioClip loadingAudioClip;

        [Header("Ambient")]
        [Tooltip("Looping background soundscape for the globe. Played non-spatial; ducks down while TTS is speaking.")]
        public AudioClip globeAmbientClip;

        [Tooltip("Optional pre-configured AudioSource for the ambient loop. If null, one is created at runtime.")]
        public AudioSource ambientAudioSource;

        [Range(0f, 1f)]
        public float ambientVolume = 0.3f;

        [Range(0f, 1f)]
        public float ambientDuckedVolume = 0.05f;

        public Sprite MutedButton;
        public Sprite UnmutedButton;
        public Image ToggleTTSImage;

        public float ambientFadeSeconds = 0.5f;

        private Coroutine ambientFadeRoutine;

        private Coroutine activeRoutine;
        private readonly List<Coroutine> activeFetches = new List<Coroutine>();
        private bool isLoadingPlaying;

        // Remembered last narration request, so ToggleEnabled() can resume after
        // the user mutes and unmutes mid-article.
        private string pendingHeadline;
        private string pendingCountryName;
        private bool pendingHasLatLon;
        private float pendingLat;
        private float pendingLon;

        private void Awake()
        {
            if (globe == null)
            {
                globe = FindAnyObjectByType<WorldMapGlobe>();
            }
            EnsureAudioSource();
            EnsureAmbientSource();
        }

        private void EnsureAmbientSource()
        {
            if (globeAmbientClip == null) return;
            if (ambientAudioSource == null)
            {
                GameObject go = new GameObject("SpatialNewsAudio_Ambient");
                go.transform.SetParent(transform, false);
                ambientAudioSource = go.AddComponent<AudioSource>();
            }
            ambientAudioSource.clip = globeAmbientClip;
            ambientAudioSource.loop = true;
            ambientAudioSource.spatialBlend = 0f;
            ambientAudioSource.playOnAwake = false;
            ambientAudioSource.volume = ambientVolume;
            if (!ambientAudioSource.isPlaying) ambientAudioSource.Play();
        }

        private void FadeAmbientTo(float target)
        {
            if (ambientAudioSource == null) return;
            if (ambientFadeRoutine != null) StopCoroutine(ambientFadeRoutine);
            ambientFadeRoutine = StartCoroutine(FadeAmbientRoutine(target));
        }

        private IEnumerator FadeAmbientRoutine(float target)
        {
            float start = ambientAudioSource.volume;
            float dur = Mathf.Max(0.0001f, ambientFadeSeconds);
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                ambientAudioSource.volume = Mathf.Lerp(start, target, t / dur);
                yield return null;
            }
            ambientAudioSource.volume = target;
            ambientFadeRoutine = null;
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
            // Route through the configured Spatializer Plugin (Meta XR Audio) for
            // HRTF binaural rendering instead of plain stereo pan + distance.
            audioSource.spatialize = useHrtfSpatializer;
            audioSource.spatializePostEffects = useHrtfSpatializer;
        }

        /// <summary>
        /// Plays the headline from the given country's location on the globe.
        /// </summary>
        /// <param name="headline">Text to synthesise and speak.</param>
        /// <param name="countryName">Used to look up the country's centre on the globe (and optionally prefixed to the speech).</param>
        /// <param name="sentimentText">Optional short string (e.g. the headline title) used for sentiment classification. Falls back to <paramref name="headline"/> when null/empty — fine for short headline-title narrations, but pass the title explicitly when <paramref name="headline"/> is a full article body.</param>
        public void PlayHeadline(string headline, string countryName, string sentimentText = null)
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

            StopLoading();
            // Remember so ToggleEnabled() can resume this if the user unmutes.
            pendingHeadline = headline;
            pendingCountryName = countryName;
            pendingHasLatLon = false;
            if (!ttsEnabled) return;

            int idx = globe.GetCountryIndex(countryName);
            if (idx < 0)
            {
                Debug.LogWarning($"[SpatialNewsAudio] Country '{countryName}' not found on globe; playing from globe centre.");
                PlayAtLocal(headline, countryName, Vector3.zero, sentimentText);
                return;
            }

            Country c = globe.countries[idx];
            Vector3 local = c.center.normalized * (globeLocalRadius + surfaceOffset);
            PlayAtLocal(headline, countryName, local, sentimentText);
        }

        /// <summary>
        /// Plays the headline at a specific lat/lon on the globe (degrees).
        /// </summary>
        public void PlayHeadlineAtLatLon(string headline, string countryName, float latDeg, float lonDeg, string sentimentText = null)
        {
            if (string.IsNullOrWhiteSpace(headline)) return;

            pendingHeadline = headline;
            pendingCountryName = countryName;
            pendingHasLatLon = true;
            pendingLat = latDeg;
            pendingLon = lonDeg;
            if (!ttsEnabled) return;

            Vector3 local = GlobeGeoUtils.LatLonToLocal(latDeg, lonDeg, globeLocalRadius + surfaceOffset);
            PlayAtLocal(headline, countryName, local, sentimentText);
        }

        private void PlayAtLocal(string headline, string countryName, Vector3 globeLocalPos, string sentimentText)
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

            // Cancel any in-flight previous narration / fetches, but leave the
            // loading clip alone — FetchAndPlayRoutine will transition from loading
            // → ping → TTS so the user doesn't hear a gap.
            CancelActiveNarration();

            FadeAmbientTo(ambientDuckedVolume);

            string toSpeak = (announceCountryName && !string.IsNullOrWhiteSpace(countryName))
                ? $"{countryName}. {headline}"
                : headline;

            string sentimentSubject = string.IsNullOrWhiteSpace(sentimentText) ? headline : sentimentText;

            activeRoutine = StartCoroutine(FetchAndPlayRoutine(toSpeak, sentimentSubject));
        }

        private void CancelActiveNarration()
        {
            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }
            for (int i = 0; i < activeFetches.Count; i++)
            {
                if (activeFetches[i] != null) StopCoroutine(activeFetches[i]);
            }
            activeFetches.Clear();
            // Only stop the audioSource if it's playing TTS (not the loading loop) —
            // we want the loading clip to keep going until the new narration is ready.
            if (audioSource != null && audioSource.isPlaying && audioSource.clip != loadingAudioClip)
            {
                audioSource.Stop();
                audioSource.loop = false;
            }
        }

        /// <summary>
        /// Flips <see cref="ttsEnabled"/>. When disabling, stops any active
        /// playback. When enabling, restarts the most recent narration request
        /// from the beginning so the user doesn't have to reload the article.
        /// Wire a UI button's OnClick to this method.
        /// </summary>
        public void ToggleEnabled()
        {
            ttsEnabled = !ttsEnabled;
            if (!ttsEnabled)
            {
                Stop(false);
                ToggleTTSImage.sprite = MutedButton;
                return;
            }
            else
            {
                ToggleTTSImage.sprite = UnmutedButton;
            }
            if (string.IsNullOrWhiteSpace(pendingHeadline)) return;
            if (pendingHasLatLon)
            {
                PlayHeadlineAtLatLon(pendingHeadline, pendingCountryName, pendingLat, pendingLon);
            }
            else
            {
                PlayHeadline(pendingHeadline, pendingCountryName);
            }
        }

        /// <summary>Stops any active TTS playback and aborts any in-flight fetches.</summary>
        public void Stop(bool ClearHeadline)
        {
            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }
            for (int i = 0; i < activeFetches.Count; i++)
            {
                if (activeFetches[i] != null) StopCoroutine(activeFetches[i]);
            }
            activeFetches.Clear();
            isLoadingPlaying = false;
            if (audioSource != null)
            {
                if (audioSource.isPlaying) audioSource.Stop();
                audioSource.loop = false;
            }
            if (ClearHeadline)
            {
                pendingHeadline = null;
            }
            FadeAmbientTo(ambientVolume);
        }

        /// <summary>
        /// Starts the looping loading clip on the country's spatial AudioSource.
        /// Cancels any in-flight narration / loading on the previous country so a
        /// rapid re-selection cleanly transfers the sound to the new position.
        /// </summary>
        public void StartLoading(string countryName)
        {
            if (loadingAudioClip == null) return;
            if (globe == null)
            {
                Debug.LogWarning("[SpatialNewsAudio] StartLoading: no globe assigned.");
                return;
            }
            int idx = globe.GetCountryIndex(countryName);
            Vector3 local = idx >= 0
                ? globe.countries[idx].center.normalized * (globeLocalRadius + surfaceOffset)
                : Vector3.zero;
            StartLoadingAtLocal(local);
        }

        /// <summary>Starts the looping loading clip at the given local-space position on the globe.</summary>
        public void StartLoadingAtLocal(Vector3 globeLocalPos)
        {
            if (loadingAudioClip == null) return;

            EnsureAudioSource();
            ApplyAudioSourceSettings();

            // Halts any TTS narration / fetches / prior loading loop on the old country
            // so a re-selection during loading cleanly transfers the sound to the new position.
            Stop(true);

            if (globe != null && audioSource.transform.parent != globe.transform)
            {
                audioSource.transform.SetParent(globe.transform, false);
            }
            audioSource.transform.localPosition = globeLocalPos;

            audioSource.clip = loadingAudioClip;
            audioSource.loop = true;
            audioSource.pitch = 1f;
            audioSource.Play();
            isLoadingPlaying = true;
        }

        /// <summary>
        /// Stops the loading clip. No-op once TTS has started (TTS sets its own
        /// non-looping clip, so this won't interrupt narration).
        /// </summary>
        public void StopLoading()
        {
            if (!isLoadingPlaying) return;
            isLoadingPlaying = false;
            if (audioSource == null) return;
            if (audioSource.clip == loadingAudioClip && audioSource.isPlaying)
            {
                audioSource.Stop();
            }
            audioSource.loop = false;
        }

        [Serializable]
        private class TtsRequestBody
        {
            public string text;
        }

        private class ChunkSlot
        {
            public AudioClip clip;
            public bool done;
        }

        private IEnumerator FetchAndPlayRoutine(string text, string sentimentSubject)
        {
            List<string> chunks = (maxCharsPerRequest > 0)
                ? SplitIntoSentenceChunks(text, maxCharsPerRequest)
                : new List<string> { text };

            if (chunks.Count == 0)
            {
                activeRoutine = null;
                yield break;
            }

            // Pipeline: kick off the next chunk's fetch while the current chunk plays,
            // so playback runs back-to-back instead of fetch-then-play-then-fetch.
            var slots = new ChunkSlot[chunks.Count];
            StartFetch(chunks, slots, 0);

            // Sentiment classification runs in parallel with chunk 0 fetch. The
            // result drives the ping pitch played just before TTS.
            string sentiment = null;
            bool sentimentDone = false;
            if (!string.IsNullOrWhiteSpace(sentimentSubject))
            {
                Coroutine sc = StartCoroutine(FetchSentimentRoutine(sentimentSubject, s =>
                {
                    sentiment = s;
                    sentimentDone = true;
                }));
                activeFetches.Add(sc);
            }
            else
            {
                sentimentDone = true;
            }

            // Wait for sentiment OR timeout. Loading clip keeps looping the whole time.
            float waited = 0f;
            while (!sentimentDone && waited < sentimentTimeoutSeconds)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            float pingPitch = ResolvePingPitch(sentiment);

            // Hand off from loading loop → ping → TTS.
            StopLoading();
            yield return PlayPingRoutine(pingPitch);

            for (int i = 0; i < chunks.Count; i++)
            {
                // Start prefetch for the next chunk immediately, so it overlaps with
                // the current chunk's playback (and with the wait for the current
                // chunk's fetch if it's still in flight).
                if (i + 1 < chunks.Count)
                {
                    StartFetch(chunks, slots, i + 1);
                }

                while (!slots[i].done) yield return null;

                AudioClip clip = slots[i].clip;
                slots[i].clip = null; // drop the reference once played

                if (clip == null)
                {
                    // FetchChunk already logged the reason. Abort the rest of the article.
                    Stop(false);
                    yield break;
                }

                if (volumeBoost > 1.0001f)
                {
                    clip = AmplifyClip(clip, volumeBoost);
                }

                audioSource.clip = clip;
                audioSource.loop = false;
                audioSource.pitch = 1f;
                audioSource.Play();

                while (audioSource.isPlaying)
                {
                    yield return null;
                }
            }

            activeFetches.Clear();
            activeRoutine = null;
            // Narration ran to completion — don't replay it on the next unmute.
            pendingHeadline = null;
            FadeAmbientTo(ambientVolume);
        }

        private float ResolvePingPitch(string sentiment)
        {
            if (sentiment == "positive") return positivePitch;
            if (sentiment == "negative") return negativePitch;
            return neutralPitch;
        }

        private IEnumerator PlayPingRoutine(float pitch)
        {
            if (pingAudioSource == null || pingAudioSource.clip == null) yield break;
            pingAudioSource.pitch = pitch;
            pingAudioSource.Play();
            // Block TTS until the ping finishes. Higher pitch shortens playback;
            // dividing by pitch keeps us aligned with what the user actually hears.
            float dur = pingAudioSource.clip.length / Mathf.Max(0.01f, pitch);
            yield return new WaitForSeconds(dur);
        }

        [Serializable]
        private class SentimentRequestBody
        {
            public string text;
        }

        [Serializable]
        private class SentimentResponse
        {
            public string status;
            public string sentiment;
            public string message;
        }

        private IEnumerator FetchSentimentRoutine(string text, Action<string> onDone)
        {
            string url = $"{backendUrl}/sentiment";
            string json = JsonUtility.ToJson(new SentimentRequestBody { text = text });
            byte[] bodyBytes = Encoding.UTF8.GetBytes(json);

            using (UnityWebRequest req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(bodyBytes) { contentType = "application/json" };
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                // Independent of the in-routine race in FetchAndPlayRoutine —
                // this is the network-level safety net.
                req.timeout = Mathf.Max(2, Mathf.CeilToInt(sentimentTimeoutSeconds) + 2);
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[SpatialNewsAudio] Sentiment fetch failed ({req.responseCode}): {req.error}");
                    onDone(null);
                    yield break;
                }

                try
                {
                    var resp = JsonUtility.FromJson<SentimentResponse>(req.downloadHandler.text);
                    onDone(resp != null ? resp.sentiment : null);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[SpatialNewsAudio] Sentiment parse failed: {e.Message}");
                    onDone(null);
                }
            }
        }

        private void StartFetch(List<string> chunks, ChunkSlot[] slots, int idx)
        {
            if (slots[idx] != null) return;
            var slot = new ChunkSlot();
            slots[idx] = slot;
            Coroutine c = StartCoroutine(FetchChunk(chunks[idx], clip =>
            {
                slot.clip = clip;
                slot.done = true;
            }));
            activeFetches.Add(c);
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
        /// Multiplies every sample by <paramref name="gain"/> and returns a fresh
        /// AudioClip. We can't just bump AudioSource.volume because Unity clamps
        /// it to 1.0, and clips coming back from DownloadHandlerAudioClip can't
        /// always be written to in place. Samples are clamped to [-1, 1] to avoid
        /// integer-wrap noise; expect clipping/distortion above ~3x.
        /// </summary>
        private static AudioClip AmplifyClip(AudioClip source, float gain)
        {
            if (source == null) return null;
            int sampleCount = source.samples * source.channels;
            if (sampleCount <= 0) return source;

            float[] data = new float[sampleCount];
            source.GetData(data, 0);
            for (int i = 0; i < data.Length; i++)
            {
                float v = data[i] * gain;
                if (v > 1f) v = 1f;
                else if (v < -1f) v = -1f;
                data[i] = v;
            }

            AudioClip boosted = AudioClip.Create(
                source.name + "_boosted",
                source.samples,
                source.channels,
                source.frequency,
                false);
            boosted.SetData(data, 0);
            return boosted;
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
