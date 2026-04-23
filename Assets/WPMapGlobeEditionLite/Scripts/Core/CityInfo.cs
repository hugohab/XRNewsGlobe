using UnityEngine;
using System.Collections;

namespace WPM {
	public class CityInfo : MonoBehaviour {

		public City city;
		public WorldMapGlobe wmp;
#if ENABLE_INPUT_SYSTEM
		bool wasMouseOver;
		static readonly RaycastHit[] pointer_hits = new RaycastHit[10];
#endif

		void Start() {
			if (this.wmp==null) {
				Destroy (this);
			}
		}

#if !ENABLE_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
		void OnMouseEnter () {
			wmp.cityHighlighted = city;
			wmp.mouseIsOver = true;
		}

		void OnMouseExit () {
			wmp.cityHighlighted = null;
		}
#endif

#if ENABLE_INPUT_SYSTEM
		void LateUpdate() {
			if (wmp == null || Camera.main == null) return;
			
			bool isOver = false;
			Ray ray = Camera.main.ScreenPointToRay(wmp.input.mousePosition);
			int hitCount = Physics.RaycastNonAlloc(ray, pointer_hits, Camera.main.farClipPlane);
			for (int k = 0; k < hitCount; k++) {
				if (pointer_hits[k].collider != null && pointer_hits[k].collider.gameObject == gameObject) {
					isOver = true;
					break;
				}
			}

			if (isOver != wasMouseOver) {
				wasMouseOver = isOver;
				if (isOver) {
					wmp.cityHighlighted = city;
					wmp.mouseIsOver = true;
				} else {
					wmp.cityHighlighted = null;
				}
			}
		}
#endif

	}
}
