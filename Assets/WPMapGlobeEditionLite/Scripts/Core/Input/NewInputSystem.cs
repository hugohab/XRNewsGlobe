#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace WPM {

    public class NewInputSystem : IInputProxy {

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void SetupEventSystemOnLoad() {
            SetupEventSystem();
        }

        public virtual void Init() {
            UnityEngine.InputSystem.EnhancedTouch.EnhancedTouchSupport.Enable();
            SetupEventSystem();
        }

        static void SetupEventSystem() {
            var eventSystem = EventSystem.current;
            if (eventSystem == null) return;
            var standaloneModule = eventSystem.GetComponent<StandaloneInputModule>();
            if (standaloneModule != null) {
                Object.Destroy(standaloneModule);
                if (eventSystem.GetComponent<InputSystemUIInputModule>() == null) {
                    eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
                }
            }
        }

        public virtual Vector3 mousePosition {
            get {
                if (Application.isMobilePlatform) {
                    if (touchCount > 0 && Touch.activeFingers.Count > 0 && Touch.activeFingers[0].currentTouch.valid) {
                        return Touch.activeFingers[0].currentTouch.screenPosition;
                    }
                    return Vector3.zero;
                }
                var mouse = Mouse.current;
                if (mouse == null) return Vector3.zero;
                return mouse.position.ReadValue();
            }
        }

        public virtual bool touchSupported => Touchscreen.current != null;

        public virtual int touchCount => Touch.activeTouches.Count;

        public virtual bool GetMouseButton(int buttonIndex) {
            var mouse = Mouse.current;
            if (mouse == null) return false;
            switch (buttonIndex) {
                case 1: return !Application.isMobilePlatform && mouse.rightButton.isPressed;
                case 2: return !Application.isMobilePlatform && mouse.middleButton.isPressed;
                default:
                    if (Application.isMobilePlatform) {
                        return touchCount > 0 && Touch.activeTouches[0].isInProgress;
                    }
                    return mouse.leftButton.isPressed;
            }
        }

        public virtual bool GetMouseButtonDown(int buttonIndex) {
            var mouse = Mouse.current;
            if (mouse == null) return false;
            switch (buttonIndex) {
                case 1: return !Application.isMobilePlatform && mouse.rightButton.wasPressedThisFrame;
                case 2: return !Application.isMobilePlatform && mouse.middleButton.wasPressedThisFrame;
                default:
                    if (Application.isMobilePlatform) {
                        if (touchCount > 0) {
                            return Touch.activeTouches[0].phase == UnityEngine.InputSystem.TouchPhase.Began;
                        }
                        return false;
                    }
                    return mouse.leftButton.wasPressedThisFrame;
            }
        }

        public virtual bool GetMouseButtonUp(int buttonIndex) {
            var mouse = Mouse.current;
            if (mouse == null) return false;
            switch (buttonIndex) {
                case 1: return !Application.isMobilePlatform && mouse.rightButton.wasReleasedThisFrame;
                case 2: return !Application.isMobilePlatform && mouse.middleButton.wasReleasedThisFrame;
                default:
                    if (Application.isMobilePlatform) {
                        return touchCount > 0 && Touch.activeTouches[0].phase == UnityEngine.InputSystem.TouchPhase.Ended;
                    }
                    return mouse.leftButton.wasReleasedThisFrame;
            }
        }

        public virtual bool GetKey(KeyCode keyCode) {
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            var control = GetKeyControl(keyboard, keyCode);
            return control != null && control.isPressed;
        }

        public virtual bool GetKeyDown(KeyCode keyCode) {
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            var control = GetKeyControl(keyboard, keyCode);
            return control != null && control.wasPressedThisFrame;
        }

        public virtual float GetAxis(string axisName) {
            if (axisName == "Mouse ScrollWheel") {
                var mouse = Mouse.current;
                if (mouse == null) return 0f;
                return mouse.scroll.y.ReadValue() / 120f;
            }
            return 0f;
        }

        public virtual UnityEngine.Touch GetTouch(int index) {
            if (index >= Touch.activeTouches.Count) return default;
            var touch = Touch.activeTouches[index];
            return new UnityEngine.Touch {
                fingerId = touch.finger.index,
                position = touch.screenPosition,
                deltaPosition = touch.delta,
                phase = ConvertTouchPhase(touch.phase)
            };
        }

        static KeyControl GetKeyControl(Keyboard keyboard, KeyCode keyCode) {
            switch (keyCode) {
                case KeyCode.W: return keyboard.wKey;
                case KeyCode.A: return keyboard.aKey;
                case KeyCode.S: return keyboard.sKey;
                case KeyCode.D: return keyboard.dKey;
                default: return null;
            }
        }

        static UnityEngine.TouchPhase ConvertTouchPhase(UnityEngine.InputSystem.TouchPhase phase) {
            switch (phase) {
                case UnityEngine.InputSystem.TouchPhase.Began: return UnityEngine.TouchPhase.Began;
                case UnityEngine.InputSystem.TouchPhase.Moved: return UnityEngine.TouchPhase.Moved;
                case UnityEngine.InputSystem.TouchPhase.Stationary: return UnityEngine.TouchPhase.Stationary;
                case UnityEngine.InputSystem.TouchPhase.Ended: return UnityEngine.TouchPhase.Ended;
                case UnityEngine.InputSystem.TouchPhase.Canceled: return UnityEngine.TouchPhase.Canceled;
                default: return UnityEngine.TouchPhase.Canceled;
            }
        }
    }
}

#endif
