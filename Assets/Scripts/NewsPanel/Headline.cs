using UnityEngine;
using TMPro;

public class Headline : MonoBehaviour
{
    public TMP_Text Title;

    private void Awake()
    {
        Title = GetComponent<TMP_Text>();
    }
}
