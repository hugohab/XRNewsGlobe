using UnityEngine;

public class HeadsetHeightReset : MonoBehaviour
{

    // Update is called once per frame
    void Update()
    {
        var cam = Camera.main.transform;
        cam.localPosition = new Vector3(0f, 0f, 0f);
    }
}
