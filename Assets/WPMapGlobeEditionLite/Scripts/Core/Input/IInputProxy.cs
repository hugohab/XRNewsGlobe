using UnityEngine;

namespace WPM {

    public interface IInputProxy {
        void Init();
        bool GetMouseButton(int buttonIndex);
        bool GetMouseButtonDown(int buttonIndex);
        bool GetMouseButtonUp(int buttonIndex);
        Vector3 mousePosition { get; }
        bool touchSupported { get; }
        int touchCount { get; }
        bool GetKey(KeyCode keyCode);
        bool GetKeyDown(KeyCode keyCode);
        Touch GetTouch(int index);
        float GetAxis(string axisName);
    }
}
