using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace WPM
{
    public class NewsPanel : MonoBehaviour
    {
        public GameObject HeadlinePrefab;
        public Transform Content;
        public TMP_Text CountryText;
        public TMP_Text TextMesh;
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

        private void Awake()
        {
            Globe = WorldMapGlobe.instance;
            LineRenderer = GetComponent<LineRenderer>();
            XRCamera = Camera.main.transform;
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
            Globe.HideCountrySurfaces();
            Destroy(gameObject);
            panelActive = false;
        }


        public void SetInformation(string text, string country)
        {
            ClearHeadlines();
            this.TextMesh.text = text;
        }

        public void SetHeadlines(IList<string> titles)
        {
            ClearHeadlines();
            this.TextMesh.text = string.Empty;
            if (titles == null || HeadlinePrefab == null || Content == null) return;

            for (int i = 0; i < titles.Count; i++)
            {
                GameObject go = Instantiate(HeadlinePrefab, Content);
                Headline headline = go.GetComponent<Headline>();
                if (headline != null && headline.Title != null)
                {
                    headline.Title.text = titles[i];
                }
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

