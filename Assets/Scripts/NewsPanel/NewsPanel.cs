using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using XRNewsGlobe.News;

namespace WPM
{
    public class NewsPanel : MonoBehaviour
    {
        public GameObject HeadlinePrefab;
        public Transform Content;
        public TMP_Text CountryText;
        public TMP_Text TextMesh;
        public TMP_Text BodyText;

        [Tooltip("Root GameObject containing the headlines scroll view (with the grid layout group).")]
        public GameObject HeadlinesView;
        [Tooltip("Root GameObject containing the article scroll view (BodyText inside it).")]
        public GameObject ArticleView;

        [Tooltip("Optional spatial audio component. When an article finishes loading, its body is read aloud from the country's position on the globe.")]
        public SpatialNewsAudio SpatialAudio;
        [NonSerialized]
        public int CountryIndex = 1;
        [NonSerialized]
        public string CountryName;
        [NonSerialized]
        public Vector3 CountryCenter;

        public Transform Left;
        public Transform Top;
        public Transform Right;
        public Transform Bottom;

        public Transform Pin;


        private WorldMapGlobe Globe;
        private LineRenderer LineRenderer;
        private Transform XRCamera;

        public static bool panelActive = false;

        private List<HeadlineEntry> lastEntries;

        private void Awake()
        {
            Globe = WorldMapGlobe.instance;
            LineRenderer = GetComponent<LineRenderer>();
            XRCamera = Camera.main.transform;
            if (SpatialAudio == null) SpatialAudio = FindAnyObjectByType<SpatialNewsAudio>();
        }

        private void Update()
        {
            Transform closest = FindClosestAnchor();
            if (CountryIndex != -1)
            {
                CountryCenter = Globe.countries[CountryIndex].center;
                Pin.position = Globe.transform.TransformPoint(CountryCenter);
                LineRenderer.SetPosition(0, Pin.position);
                LineRenderer.SetPosition(1, closest.TransformPoint(Right.position));
            }
            Pin.LookAt(Globe.transform);
        }

        public void Close()
        {
            if (SpatialAudio != null) SpatialAudio.Stop(true);
            Globe.HideCountrySurfaces();
            Destroy(gameObject);
            panelActive = false;
        }


        public void SetInformation(string text, string country)
        {
            ClearHeadlines();
            if (BodyText != null) BodyText.text = string.Empty;
            this.TextMesh.text = text;
            if (CountryText != null) CountryText.text = country;
            ShowHeadlinesView();
        }

        public void SetHeadlines(IList<HeadlineEntry> entries)
        {
            lastEntries = entries != null ? new List<HeadlineEntry>(entries) : null;
            this.TextMesh.text = string.Empty;
            if (BodyText != null) BodyText.text = string.Empty;
            PopulateHeadlines();
            ShowHeadlinesView();
        }

        public void ShowArticle(string articleUrl, string fallbackBody, string headlineTitle = null)
        {
            // Hide and dispose the headline list. Toggling the view GameObjects
            // handles the visible state for prefabs that wire HeadlinesView /
            // ArticleView; destroying the children also covers prefabs that
            // don't, so the headlines reliably disappear behind the article.
            ClearHeadlines();
            if (BodyText != null) BodyText.text = fallbackBody ?? string.Empty;
            ShowArticleView();

            if (string.IsNullOrWhiteSpace(articleUrl) || NewsManager.Instance == null)
            {
                // No fetch will happen — the loading clip (if any) would never
                // get stopped by the normal success path, so cut it here.
                if (SpatialAudio != null) SpatialAudio.StopLoading();
                return;
            }

            if (SpatialAudio != null && CountryIndex >= 0 && Globe != null && CountryIndex < Globe.countries.Length)
            {
                SpatialAudio.StartLoading(Globe.countries[CountryIndex].name);
            }

            NewsManager.Instance.GetArticle(
                articleUrl,
                extract =>
                {
                    if (this == null || BodyText == null) return;
                    BodyText.text = extract.textContent;
                    if (SpatialAudio != null && !string.IsNullOrWhiteSpace(extract.textContent))
                    {
                        string country = (CountryIndex >= 0 && Globe != null && CountryIndex < Globe.countries.Length)
                            ? Globe.countries[CountryIndex].name
                            : null;
                        // PlayHeadline stops the loading clip internally once
                        // sentiment is ready, then plays the ping + TTS.
                        SpatialAudio.PlayHeadline(extract.textContent, country, headlineTitle);
                    }
                    else if (SpatialAudio != null)
                    {
                        SpatialAudio.StopLoading();
                    }
                },
                _ =>
                {
                    if (SpatialAudio != null) SpatialAudio.StopLoading();
                });
        }

        public void Back()
        {
            if (BodyText != null) BodyText.text = string.Empty;
            if (SpatialAudio != null) SpatialAudio.Stop(true);
            PopulateHeadlines();
            ShowHeadlinesView();
        }

        private void ShowHeadlinesView()
        {
            if (HeadlinesView != null) HeadlinesView.SetActive(true);
            if (ArticleView != null) ArticleView.SetActive(false);
        }

        private void ShowArticleView()
        {
            if (HeadlinesView != null) HeadlinesView.SetActive(false);
            if (ArticleView != null) ArticleView.SetActive(true);
        }

        private void PopulateHeadlines()
        {
            ClearHeadlines();
            if (lastEntries == null || HeadlinePrefab == null || Content == null) return;

            for (int i = 0; i < lastEntries.Count; i++)
            {
                GameObject go = Instantiate(HeadlinePrefab, Content);
                Headline headline = go.GetComponent<Headline>();
                if (headline == null) continue;
                if (headline.Title != null) headline.Title.text = lastEntries[i].title;
                headline.Body = lastEntries[i].body;
                headline.Url = lastEntries[i].url;
                headline.Panel = this;
            }
        }

        private void ClearHeadlines()
        {
            if (Content == null) return;
            for (int i = Content.childCount - 1; i >= 0; i--)
            {
                Destroy(Content.GetChild(i).gameObject);
            }
        }

        private Transform FindClosestAnchor()
        {
            float L = (Left.position - Pin.position).sqrMagnitude;
            float T = (Top.position - Pin.position).sqrMagnitude;
            float R = (Right.position - Pin.position).sqrMagnitude;
            float B = (Bottom.position - Pin.position).sqrMagnitude;

            float min = Mathf.Min(L, T, R, B);

            if (min == L) return Left;
            else if (min == T) return Top;
            else if (min == R) return Right;
            else return Bottom;
        }
    }
}

