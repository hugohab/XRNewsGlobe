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

        private void Awake()
        {
            Globe = WorldMapGlobe.instance;
        }

        private void Update()
        {
            if (CountryIndex != -1)
            {
                CountryCenter = Globe.countries[CountryIndex].center;
                Pin.position = CountryCenter;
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

