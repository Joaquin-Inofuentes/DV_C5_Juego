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
        private const float RoomButtonHeight = 92f;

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
        private GameObject _mapButton;

        /// <summary>El nombre es el color elegido (el atajo de pruebas ?nombre= manda).</summary>
        public string Username => _preset && _usernameInput != null ? _usernameInput.text : Hues.Names[Hues.Saved];
        private bool _preset;

        private void Awake()
        {
            // En tablet/navegador no hay teclado comodo: se propone un nombre valido.
            if (_usernameInput != null && (string.IsNullOrEmpty(_usernameInput.text) || _usernameInput.text == "Username"))
                _usernameInput.text = (Redes.Photon.TouchSticks.Active ? "Tablet" : "PC") + UnityEngine.Random.Range(10, 99);

            if (_usernameInput != null)
            {
                _usernameInput.characterLimit = MatchSetup.MaxNameLength;
                string preset = RedesLog.ReadArgument("-nombre");   // atajo de pruebas: ?nombre=...
                if (preset != null) { _usernameInput.characterLimit = 0; _usernameInput.text = preset; _preset = true; }
            }

            if (_backButton != null) _backButton.onClick.AddListener(() => OnBackClicked?.Invoke());
            BuildMapButton();
        }

        /// <summary>Quien crea la sala elige el mapa.</summary>
        private void BuildMapButton()
        {
            if (_backButton == null) return;
            // Abajo a la derecha, en espejo del boton de volver: dentro del panel taparia la lista de salas.
            var back = (RectTransform)_backButton.transform;
            var map = Instantiate(_backButton, back.parent);
            map.name = "MapButton";
            map.onClick = new Button.ButtonClickedEvent();   // sin el "volver" que trae la copia
            _mapButton = map.gameObject;
            var rect = (RectTransform)map.transform;
            rect.anchorMin = new Vector2(1f - back.anchorMax.x, back.anchorMin.y);
            rect.anchorMax = new Vector2(1f - back.anchorMin.x, back.anchorMax.y);
            rect.pivot = new Vector2(1f - back.pivot.x, back.pivot.y);
            rect.sizeDelta = new Vector2(Mathf.Max(back.sizeDelta.x, 400f), back.sizeDelta.y);
            rect.anchoredPosition = new Vector2(-back.anchoredPosition.x, back.anchoredPosition.y);
            MapButton.Attach(map);
        }

        public void SetUsername(string value)
        {
            if (_usernameInput != null) _usernameInput.text = value;
        }

        private int _statusSize;
        private Text _nameTitle;

        public void ShowStatus(string message)
        {
            if (_statusText == null) return;
            if (_statusSize == 0) _statusSize = _statusText.fontSize;
            TextFit.OneLine(_statusText, message, _statusSize);
        }

        private Button _startButton;

        /// <summary>Anfitrion esperando: puede arrancar sin llenar la sala (la IA completa los puestos).</summary>
        private void Update()
        {
            var match = Redes.Photon.MatchNetworkController.Instance;
            bool can = match != null && match.Object != null && match.Object.IsValid && match.CanStartNow && !match.StartRequested;
            if (can && _startButton == null && _backButton != null)
            {
                var back = (RectTransform)_backButton.transform;
                _startButton = Instantiate(_backButton, back.parent);
                _startButton.name = "StartButton";
                _startButton.onClick = new Button.ButtonClickedEvent();
                _startButton.onClick.AddListener(() => { if (Redes.Photon.MatchNetworkController.Instance != null) Redes.Photon.MatchNetworkController.Instance.StartRequested = true; });
                var rect = (RectTransform)_startButton.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.sizeDelta = new Vector2(520f, 84f);
                rect.anchoredPosition = new Vector2(0f, 4f);
                var label = _startButton.GetComponentInChildren<Text>(true);
                if (label != null) label.text = "START NOW";
            }
            if (_startButton != null && _startButton.gameObject.activeSelf != can) _startButton.gameObject.SetActive(can);
            // Dentro de la sala siempre se puede volver.
            bool waiting = match != null && match.Object != null && match.Object.IsValid && match.Phase == MatchPhase.WaitingForPlayers;
            if (waiting && _backButton != null && !_backButton.gameObject.activeSelf) _backButton.gameObject.SetActive(true);
            if (waiting && _playerCountText != null)
            {
                _playerCountText.alignment = TextAnchor.UpperCenter;   // las lineas crecen hacia abajo, sin pisar el titulo
                _playerCountText.verticalOverflow = VerticalWrapMode.Overflow;
                    {
                    int left = match.StartsIn;
                    string next = match.StartRequested ? "Starting..." : left > 0 ? $"Starting in {left}..." : "Waiting for players. AI fills empty seats";
                    _playerCountText.text = $"Players: {_count}/{MatchSetup.Size}\n{MatchSetup.Name(MatchSetup.Active)}\n{next}";
                }
            }
        }

        private int _count = 1;

        public void ShowPlayerCount(int current)
        {
            if (current > 0) _count = current;
            if (_playerCountText == null) return;
            _playerCountText.gameObject.SetActive(current > 0);
            _playerCountText.text = $"Players: {current}/{MatchSetup.Size}";
        }

        /// <summary>El nombre se elige antes de entrar: dentro de la sala solo estorba.</summary>
        private void ShowNameControls(bool visible)
        {
            if (_usernameInput != null)
            {
                _usernameInput.gameObject.SetActive(visible && _preset);
                // El rotulo "Enter your name" es un texto suelto de la escena.
                foreach (Text text in GetComponentsInChildren<Text>(true))
                    if (text.text == "Enter your name") _nameTitle = text;
                if (_nameTitle != null) _nameTitle.gameObject.SetActive(visible && _preset);
            }
            foreach (Button button in new[] { _ramboButton, _t600Button, _lionButton })
                if (button != null) button.gameObject.SetActive(visible && _preset);
        }

        public void ShowButtons()
        {
            ShowNameControls(true);
            if (_playerCountText != null) _playerCountText.gameObject.SetActive(false);   // fuera de una sala no hay cuenta
            if (_hostButton != null) _hostButton.gameObject.SetActive(true);
            if (_mapButton != null) _mapButton.SetActive(true);
            if (_backButton != null) _backButton.gameObject.SetActive(true);
            if (_roomListContainer != null) _roomListContainer.gameObject.SetActive(true);
        }

        public void HideButtons()
        {
            ShowNameControls(false);
            if (_hostButton != null) _hostButton.gameObject.SetActive(false);
            if (_mapButton != null) _mapButton.SetActive(false);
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

        /// <summary>Nombre de la sala sin el numero que la hace unica.</summary>
        public static string RoomTitle(string sessionName)
        {
            int mark = sessionName.LastIndexOf('#');
            return mark > 0 ? sessionName.Substring(0, mark) : sessionName;
        }

        private static string RoomMode(SessionInfo session)
        {
            int mode = session.Properties != null && session.Properties.TryGetValue(MatchSetup.ModeKey, out SessionProperty p) ? (int)p : (int)Mode.Teams;
            return mode == (int)Mode.Escort || mode == (int)Mode.Campaign || MatchSetup.IsWar((Mode)mode) ? MatchSetup.Name((Mode)mode) : $"{MatchSetup.Name((Mode)mode)} · {Maps.MapDefs.Name(Maps.MapDefs.Of(session))}";
        }

        private void CreateRoomButton(SessionInfo session, Action<string> onJoinClicked)
        {
            var buttonObject = new GameObject("RoomButton", typeof(RectTransform));
            buttonObject.transform.SetParent(_roomListContainer, false);
            buttonObject.GetComponent<RectTransform>().sizeDelta = new Vector2(RoomButtonWidth, RoomButtonHeight);

            var button = buttonObject.AddComponent<Button>();
            string sessionName = session.Name;
            button.onClick.AddListener(() => onJoinClicked?.Invoke(sessionName));

            Text label = CreateLabel("Text", $"JOIN {RoomTitle(session.Name)}\n{RoomMode(session)}  {session.PlayerCount}/{session.MaxPlayers}", RoomButtonFontSize, buttonObject.transform);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(16f, 4f);
            label.rectTransform.offsetMax = new Vector2(-16f, -4f);

            ApplyButtonStyle(button);
            buttonObject.AddComponent<ButtonFx>();
            buttonObject.AddComponent<PanelFx>().FromScale = 0.8f;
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
            text.horizontalOverflow = HorizontalWrapMode.Overflow;   // el rect creado por codigo es angosto
            text.verticalOverflow = VerticalWrapMode.Overflow;
            UiFxInstaller.StabilizeText(text);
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
