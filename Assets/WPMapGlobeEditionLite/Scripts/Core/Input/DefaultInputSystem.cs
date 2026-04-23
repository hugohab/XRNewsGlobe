#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM

using UnityEngine;

namespace WPM {

    public class DefaultInputSystem : IInputProxy {

        public virtual void Init() { }

        public virtual Vector3 mousePosition => Input.mousePosition;

        public virtual bool touchSupported => Input.touchSupported;

        public virtual int touchCount => Input.touchCount;

        public virtual float GetAxis(string axisName) {
            return Input.GetAxis(axisName);
        }

        public virtual bool GetKey(KeyCode keyCode) {
            return Input.GetKey(keyCode);
        }

        public virtual bool GetKeyDown(KeyCode keyCode) {
            return Input.GetKeyDown(keyCode);
        }

        public virtual bool GetMouseButton(int buttonIndex) {
            return Input.GetMouseButton(buttonIndex);
        }

        public virtual bool GetMouseButtonDown(int buttonIndex) {
            return Input.GetMouseButtonDown(buttonIndex);
        }

        public virtual bool GetMouseButtonUp(int buttonIndex) {
            return Input.GetMouseButtonUp(buttonIndex);
        }

        public virtual Touch GetTouch(int index) {
            return Input.GetTouch(index);
        }
    }
}

#endif
