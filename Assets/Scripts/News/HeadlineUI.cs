using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace XRNewsGlobe.News
{
    public class HeadlineUI : MonoBehaviour
    {
        [Tooltip("World-space canvas root that contains the panel. The panel will be moved/oriented as a whole.")]
        public Transform panelRoot;

        [Tooltip("Title label (e.g., the country name).")]
        public TMP_Text titleLabel;

        [Tooltip("Three headline labels in display order.")]
        public TMP_Text[] headlineLabels = new TMP_Text[3];

        [Tooltip("Optional status label for loading/error/unsupported messages.")]
        public TMP_Text statusLabel;

        [Tooltip("Camera the panel will face. Falls back to Camera.main.")]
        public Transform faceCamera;

        [Tooltip("Distance to push the panel out from the globe surface (world units).")]
        public float surfaceOffset = 0.05f;

        private void Awake()
        {
            if (panelRoot == null) panelRoot = transform;
            if (faceCamera == null && Camera.main != null) faceCamera = Camera.main.transform;
            Hide();
        }

        private void LateUpdate()
        {
            if (!panelRoot.gameObject.activeSelf) return;
            Transform target = faceCamera != null ? faceCamera : (Camera.main != null ? Camera.main.transform : null);
            if (target == null) return;
            Vector3 dir = panelRoot.position - target.position;
            if (dir.sqrMagnitude > 0.0001f)
            {
                panelRoot.rotation = Quaternion.LookRotation(dir, Vector3.up);
            }
        }

        public void ShowLoading(string countryName, Vector3 worldAnchor)
        {
            PlaceAt(worldAnchor);
            SetTitle(countryName);
            ClearHeadlines();
            SetStatus("Loading headlines…");
        }

        public void ShowHeadlines(string countryName, List<string> titles, Vector3 worldAnchor)
        {
            PlaceAt(worldAnchor);
            SetTitle(countryName);
            SetStatus(string.Empty);

            for (int i = 0; i < headlineLabels.Length; i++)
            {
                if (headlineLabels[i] == null) continue;
                if (titles != null && i < titles.Count)
                {
                    headlineLabels[i].text = $"{i + 1}. {titles[i]}";
                    headlineLabels[i].gameObject.SetActive(true);
                }
                else
                {
                    headlineLabels[i].text = string.Empty;
                    headlineLabels[i].gameObject.SetActive(false);
                }
            }

            if (titles == null || titles.Count == 0) SetStatus("No headlines available.");
        }

        public void ShowError(string countryName, string error, Vector3 worldAnchor)
        {
            PlaceAt(worldAnchor);
            SetTitle(countryName);
            ClearHeadlines();
            SetStatus($"Error: {error}");
        }

        public void ShowUnsupported(string countryName, Vector3 worldAnchor)
        {
            PlaceAt(worldAnchor);
            SetTitle(countryName);
            ClearHeadlines();
            SetStatus("News not available for this country.");
        }

        public void Hide()
        {
            if (panelRoot != null) panelRoot.gameObject.SetActive(false);
        }

        private void PlaceAt(Vector3 worldAnchor)
        {
            Vector3 outward = (worldAnchor - GetGlobeCenter()).normalized;
            panelRoot.position = worldAnchor + outward * surfaceOffset;
            panelRoot.gameObject.SetActive(true);
        }

        private Vector3 GetGlobeCenter()
        {
            var globe = FindAnyObjectByType<WPM.WorldMapGlobe>();
            return globe != null ? globe.transform.position : Vector3.zero;
        }

        private void SetTitle(string text)
        {
            if (titleLabel != null) titleLabel.text = text;
        }

        private void SetStatus(string text)
        {
            if (statusLabel == null) return;
            statusLabel.text = text;
            statusLabel.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        private void ClearHeadlines()
        {
            for (int i = 0; i < headlineLabels.Length; i++)
            {
                if (headlineLabels[i] == null) continue;
                headlineLabels[i].text = string.Empty;
                headlineLabels[i].gameObject.SetActive(false);
            }
        }
    }
}
