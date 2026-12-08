using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.UI;
using Redes.Core;

namespace Redes.Views
{
    /// <summary>
    /// MVC view for the lobby: username, create-room button, the live room list and the player counter.
    /// It never decides what happens next; clicks are forwarded through events and persistent UnityEvents.
    /// </summary>
    public class LobbyView : MonoBehaviour
    {
        private const string DefaultUsername = "Player";
        private const int RoomButtonFontSize = 28;
        private const float RoomButtonWidth = 480f;
        private const float RoomButtonHeight = 64f;

        [SerializeField] private Text _statusText;
        [SerializeField] private Text _playerCountText;
        [SerializeField] private InputField _usernameInput;
        [SerializeField] private Transform _roomListContainer;
        [SerializeField] private Font _buttonFont;
        [SerializeField] private Button _hostButton;
        [SerializeField] private Button _ramboButton;
        [SerializeField] private Button _t600Button;
        [SerializeField] private Button _lionButton;
        [SerializeField] private Button _backButton;

        public event Action OnBackClicked;

        public string Username => _usernameInput != null ? _usernameInput.text : DefaultUsername;

        private void Awake()
        {
            if (_backButton != null) _backButton.onClick.AddListener(() => OnBackClicked?.Invoke());
        }

        public void SetUsername(string value)
        {
            if (_usernameInput != null) _usernameInput.text = value;
        }

        public void ShowStatus(string message)
        {
            if (_statusText != null) _statusText.text = message;
        }

        public void ShowPlayerCount(int current)
        {
            if (_playerCountText != null)
                _playerCountText.text = $"Players: {current}/{GameConstants.MIN_PLAYERS_TO_START}";
        }

        public void ShowButtons()
        {
            if (_hostButton != null) _hostButton.gameObject.SetActive(true);
            if (_backButton != null) _backButton.gameObject.SetActive(true);
            if (_roomListContainer != null) _roomListContainer.gameObject.SetActive(true);
        }

        public void HideButtons()
        {
            if (_hostButton != null) _hostButton.gameObject.SetActive(false);
            if (_backButton != null) _backButton.gameObject.SetActive(false);
            if (_roomListContainer != null) _roomListContainer.gameObject.SetActive(false);
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
        }

        public void PopulateRooms(List<SessionInfo> sessions, Action<string> onJoinClicked)
        {
            if (_roomListContainer == null) return;

            _roomListContainer.gameObject.SetActive(true);
            foreach (Transform child in _roomListContainer) Destroy(child.gameObject);

            bool anyOpenRoom = false;
            if (sessions != null)
            {
                foreach (SessionInfo session in sessions)
                {
                    if (!session.IsOpen || !session.IsVisible) continue;

                    anyOpenRoom = true;
                    CreateRoomButton(session, onJoinClicked);
                }
            }

            if (!anyOpenRoom) CreateLabel("NoRoomsText", "No rooms yet. Create one.", 24);
        }

        private void CreateRoomButton(SessionInfo session, Action<string> onJoinClicked)
        {
            var buttonObject = new GameObject("RoomButton", typeof(RectTransform));
            buttonObject.transform.SetParent(_roomListContainer, false);
            buttonObject.GetComponent<RectTransform>().sizeDelta = new Vector2(RoomButtonWidth, RoomButtonHeight);

            var button = buttonObject.AddComponent<Button>();
            string sessionName = session.Name;
            button.onClick.AddListener(() => onJoinClicked?.Invoke(sessionName));

            Text label = CreateLabel("Text", $"Join: {session.Name} ({session.PlayerCount}/{session.MaxPlayers})", RoomButtonFontSize, buttonObject.transform);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(16f, 4f);
            label.rectTransform.offsetMax = new Vector2(-16f, -4f);

            ApplyButtonStyle(button);
        }

        private Text CreateLabel(string objectName, string content, int fontSize, Transform parent = null)
        {
            var labelObject = new GameObject(objectName, typeof(RectTransform));
            labelObject.transform.SetParent(parent != null ? parent : _roomListContainer, false);

            var text = labelObject.AddComponent<Text>();
            text.text = content;
            text.font = _buttonFont != null ? _buttonFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.fontStyle = FontStyle.Bold;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = fontSize;
            return text;
        }

        private void ApplyButtonStyle(Button button)
        {
            if (_ramboButton == null) return;

            var template = _ramboButton.GetComponent<Image>();
            var image = button.GetComponent<Image>() ?? button.gameObject.AddComponent<Image>();
            if (template != null)
            {
                image.sprite = template.sprite;
                image.type = template.type;
                image.pixelsPerUnitMultiplier = template.pixelsPerUnitMultiplier;
            }

            button.targetGraphic = image;
            button.colors = _ramboButton.colors;

            var templateClick = _ramboButton.GetComponent<PlaySoundOnButtonClick>();
            if (templateClick != null && button.GetComponent<PlaySoundOnButtonClick>() == null)
                button.gameObject.AddComponent<PlaySoundOnButtonClick>().Initialize(templateClick.ClickSound, templateClick.SfxGroup);
        }
    }
}
