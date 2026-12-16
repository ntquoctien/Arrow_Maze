using UnityEngine;
using UnityEngine.UI;

namespace ArrowMaze.Foundation
{
    [RequireComponent(typeof(Toggle))]
    public sealed class SettingToggle : MonoBehaviour
    {
        [SerializeField] private SettingKind kind;
        [SerializeField] private Image icon, track;
        [SerializeField] private Sprite iconOn, iconOff;
        [SerializeField] private Color trackOn, trackOff;
        [SerializeField] private RectTransform knob;
        [SerializeField] private Text state;
        private Toggle toggle;

        private void Awake()
        {
            toggle = GetComponent<Toggle>();
            toggle.onValueChanged.AddListener(OnChanged);
        }

        private void OnEnable()
        {
            bool on = GameSettings.IsOn(kind);
            toggle.SetIsOnWithoutNotify(on);
            Show(on);
        }

        private void OnChanged(bool on)
        {
            GameSettings.Set(kind, on);
            // After Set, so turning sound or vibration on is felt at once and turning it off is not.
            AudioManager.Play(on ? Sfx.ToggleOn : Sfx.ToggleOff);
            if (kind == SettingKind.Vibration && on) Haptics.Vibrate(30, 90);
            Show(on);
        }

        // The knob and the label swap sides of the track.
        private void Show(bool on)
        {
            icon.sprite = on ? iconOn : iconOff;
            track.color = on ? trackOn : trackOff;
            state.text = on ? "ON" : "OFF";
            state.alignment = on ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            knob.anchorMin = knob.anchorMax = knob.pivot = new Vector2(on ? 1 : 0, .5f);
        }
    }
}
