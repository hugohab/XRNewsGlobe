using UnityEngine;
using TMPro;
using WPM;

public class Headline : MonoBehaviour
{
    public TMP_Text Title;
    [HideInInspector] public string Body;
    [HideInInspector] public string Url;
    [HideInInspector] public NewsPanel Panel;

    private void Awake()
    {
        if (Title == null) Title = GetComponentInChildren<TMP_Text>();
    }


    public void Open()
    {
        if (Panel != null) Panel.ShowArticle(Url, Body, Title != null ? Title.text : null);
    }
}
