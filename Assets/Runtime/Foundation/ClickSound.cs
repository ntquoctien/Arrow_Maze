using UnityEngine;
using UnityEngine.UI;

namespace ArrowMaze.Foundation
{
    // Add to any Button. Toggles play their own sounds from SettingToggle.
    [RequireComponent(typeof(Button))]
    public sealed class ClickSound : MonoBehaviour
    {
        private void Awake() => GetComponent<Button>().onClick.AddListener(() => AudioManager.Play(Sfx.UiClick));
    }
}
