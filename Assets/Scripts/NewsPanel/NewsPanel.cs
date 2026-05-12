using System;
using TMPro;
using UnityEngine;

namespace WPM
{
    public class NewsPanel : MonoBehaviour
    {
        private TMP_Text TextMesh;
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

        private void Awake()
        {
            Globe = WorldMapGlobe.instance;
            LineRenderer = GetComponent<LineRenderer>();
        }

        private void Update()
        {
            if (CountryIndex != -1)
            {
                CountryCenter = Globe.countries[CountryIndex].center;
                Pin.position = Globe.transform.TransformPoint(CountryCenter);
                LineRenderer.SetPosition(0, Pin.position);
                LineRenderer.SetPosition(1, Right.TransformPoint(Right.position));
            }

        }

        public void Close()
        {
            Destroy(gameObject);
        }


        public void SetText(string text)
        {
            this.TextMesh.text = text;
        }
    }
}

