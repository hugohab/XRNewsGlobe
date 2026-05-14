using UnityEngine;
using TMPro;

public class Headline : MonoBehaviour
{
    public TMP_Text Title;

    private void Awake()
    {
        if (Title == null) Title = GetComponentInChildren<TMP_Text>();
    }


    public void Open()
    {

    }
}
