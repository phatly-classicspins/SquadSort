using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Views
{
    public sealed class BoosterButtonUI : MonoBehaviour
    {
        [SerializeField] private MoneySortBoosterType _boosterType;
        [SerializeField] private Button _button;
        [SerializeField] private GameObject _unlockedContent;
        [SerializeField] private GameObject _lockedContent;
        [SerializeField] private Image _icon;
        [SerializeField] private TextMeshProUGUI _countText;
        [SerializeField] private Image _badge;
        [SerializeField] private TextMeshProUGUI _unlockLevelText;
        [Header("Optional State Sprites")]
        [SerializeField] private Sprite _lockedButtonSprite;
        [SerializeField] private Sprite _unlockedButtonSprite;
        [SerializeField] private Sprite _countBadgeSprite;
        [SerializeField] private Sprite _addBadgeSprite;

        private Action<MoneySortBoosterType> _clickHandler;

        [Tooltip("While its booster is armed (waiting for a tap on the board) the tile pulses by this much, this many times a second.")]
        [SerializeField] private float _activePulse = 0.08f;
        [SerializeField] private float _activeRate = 2.2f;

        [Tooltip("Opacity of the whole tile while it is dimmed (Undo before the first move).")]
        [SerializeField, Range(0f, 1f)] private float _dimmedAlpha = 0.45f;

        private bool _active;
        private float _activeTime;
        private bool _unlocked = true, _dimmed;
        private CanvasGroup _group;

        public MoneySortBoosterType Type => _boosterType;

        /// <summary>Armed: the tile pulses until the booster is used or cancelled.</summary>
        public void SetActive(bool active)
        {
            if (_active == active) return;
            _active = active;
            _activeTime = 0f;
            if (!active) PulseTarget.localScale = Vector3.one;
        }

        private Transform PulseTarget => _button != null ? _button.transform : transform;

        private void Update()
        {
            if (!_active) return;
            _activeTime += Time.unscaledDeltaTime;
            float k = 0.5f - 0.5f * Mathf.Cos(_activeTime * _activeRate * Mathf.PI * 2f);
            PulseTarget.localScale = Vector3.one * (1f + _activePulse * k);
        }
        /// <summary>Dimmed: greyed out and not pressable until there is something to use it on.</summary>
        public void SetDimmed(bool dimmed)
        {
            _dimmed = dimmed;
            ApplyDimmed();
        }

        private void ApplyDimmed()
        {
            var target = PulseTarget.gameObject;
            if (_group == null && !_dimmed) return;
            if (_group == null && !target.TryGetComponent(out _group)) _group = target.AddComponent<CanvasGroup>();
            _group.alpha = _dimmed ? _dimmedAlpha : 1f;
            if (_button != null) _button.interactable = _unlocked && !_dimmed;
        }

        public Sprite Icon => _icon != null ? _icon.sprite : _button?.image?.sprite;
        public RectTransform RectTransform => _button != null ? _button.transform as RectTransform : transform as RectTransform;

        public void Bind(Action<MoneySortBoosterType> clickHandler)
        {
            _clickHandler = clickHandler;
            if (_button == null)
                throw new MissingReferenceException($"{name} requires a Button reference.");
            _button.onClick.RemoveListener(HandleClick);
            _button.onClick.AddListener(HandleClick);
        }

        public void SetState(int count, bool unlocked, int unlockLevel, Sprite configuredIcon)
        {
            count = Mathf.Max(0, count);
            if (_unlockedContent != null) _unlockedContent.SetActive(unlocked);
            if (_lockedContent != null) _lockedContent.SetActive(!unlocked);
            _unlocked = unlocked;
            if (_button != null) _button.interactable = unlocked && !_dimmed;

            if (_countText != null)
            {
                _countText.text = count > 0 ? count.ToString() : "";
            }
            if (_unlockLevelText != null) _unlockLevelText.text = $"{Mathf.Max(1, unlockLevel)}";
            if (_icon != null)
            {
                if (configuredIcon != null) _icon.sprite = configuredIcon;
            }
            if (_badge != null)
            {
                var badgeSprite = count > 0 ? _countBadgeSprite : _addBadgeSprite;
                if (badgeSprite != null) _badge.sprite = badgeSprite;
            }
            if (_button != null && _button.image != null)
            {
                var buttonSprite = unlocked ? _unlockedButtonSprite : _lockedButtonSprite;
                if (buttonSprite != null) _button.image.sprite = buttonSprite;
            }
        }

        private void HandleClick() => _clickHandler?.Invoke(_boosterType);

        private void OnDestroy()
        {
            if (_button != null) _button.onClick.RemoveListener(HandleClick);
            _clickHandler = null;
        }
    }
}
