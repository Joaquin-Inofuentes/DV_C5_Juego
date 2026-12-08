using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Redes.Views;

namespace Redes.EditorTools
{
    /// <summary>Applies one consistent, responsive look to every menu button, panel and label in Game.unity.</summary>
    public static class RedesUiPolish
    {
        private const string ScenePath = "Assets/_Redes/Scenes/Game.unity";
        private const string ButtonSpritePath = "Assets/_Redes/Art/UI/UI_RoundedButton.png";
        private const string PanelSpritePath = "Assets/_Redes/Art/UI/UI_RoundedPanel.png";

        private static Sprite _buttonSprite;
        private static Sprite _panelSprite;

        public static void Apply()
        {
            ImportSprite(ButtonSpritePath, 36);
            ImportSprite(PanelSpritePath, 36);
            _buttonSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ButtonSpritePath);
            _panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PanelSpritePath);

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Font font = Object.FindFirstObjectByType<ResultView>().GetComponentInChildren<Text>(true).font;

            StyleScalers();
            StyleMainMenu(font);
            StyleLobby(font);
            StyleResult(font);
            StyleHudCompanions();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[REDES][TEST] UI polish applied");
        }

        private static void ImportSprite(string path, int border)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = new Vector4(border, border, border, border);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }

        private static void StyleScalers()
        {
            foreach (var scaler in Object.FindObjectsByType<CanvasScaler>(FindObjectsSortMode.None))
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
                if (scaler.GetComponent<ResponsiveCanvasScaler>() == null) scaler.gameObject.AddComponent<ResponsiveCanvasScaler>();
            }
        }

        // ---------- Main menu ----------

        private static void StyleMainMenu(Font font)
        {
            var menu = Object.FindFirstObjectByType<MainMenuView>(FindObjectsInactive.Include).transform;
            StyleLabel(menu.Find("Title"), font, 104, FontStyle.Bold, new Color(1f, 0.56f, 0.2f), outline: true);
            StyleLabel(menu.Find("Subtitle"), font, 40, FontStyle.Normal, Color.white, outline: true);

            SetRect(menu.Find("Title"), new Vector2(0.5f, 0.74f), Vector2.zero, new Vector2(1500f, 200f));
            FitText(menu.Find("Title"), 40, 104);
            FitText(menu.Find("Subtitle"), 20, 40);
            SetRect(menu.Find("Subtitle"), new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(1100f, 70f));
            SetRect(menu.Find("PlayButton"), new Vector2(0.5f, 0.44f), Vector2.zero, new Vector2(460f, 110f));
            SetRect(menu.Find("QuitButton"), new Vector2(0.5f, 0.29f), Vector2.zero, new Vector2(460f, 110f));

            StyleButton(menu.Find("PlayButton"), font, Role.Primary, 54);
            StyleButton(menu.Find("QuitButton"), font, Role.Secondary, 54);
        }

        // ---------- Lobby ----------

        private static void StyleLobby(Font font)
        {
            Transform lobby = Object.FindFirstObjectByType<LobbyView>(FindObjectsInactive.Include).transform;
            var lobbyRect = (RectTransform)lobby;
            lobbyRect.anchorMin = Vector2.zero;
            lobbyRect.anchorMax = Vector2.one;
            lobbyRect.offsetMin = Vector2.zero;
            lobbyRect.offsetMax = Vector2.zero;

            Transform frame = lobby.Find("Background");
            SetRect(frame, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(900f, 820f));

            PlaceText(lobby.Find("StatusText"), font, 40, FontStyle.Bold, Color.white, 335f, 760f, 60f);
            PlaceText(lobby.Find("PlayerCountText"), font, 32, FontStyle.Normal, new Color(1f, 0.85f, 0.6f), 275f, 760f, 50f);
            PlaceText(lobby.Find("InputLabelText"), font, 30, FontStyle.Normal, Color.white, 215f, 760f, 46f);

            StyleInput(lobby.Find("UsernameInput"), font);
            SetRect(lobby.Find("UsernameInput"), new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(520f, 68f));

            Transform chips = lobby.Find("NameButtonsLayout");
            foreach (var layout in chips.GetComponents<LayoutGroup>()) Object.DestroyImmediate(layout);
            SetRect(chips, new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(520f, 64f));
            string[] chipNames = { "NameButton_Rambo", "NameButton_T600", "NameButton_Lion" };
            for (int i = 0; i < chipNames.Length; i++)
            {
                Transform chip = chips.Find(chipNames[i]);
                var rect = (RectTransform)chip;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(160f, 64f);
                rect.anchoredPosition = new Vector2((i - 1) * 180f, 0f);
                StyleButton(chip, font, Role.Chip, 30);
            }

            Transform list = lobby.Find("RoomList");
            SetRect(list, new Vector2(0.5f, 0.5f), new Vector2(0f, -85f), new Vector2(620f, 200f));
            var listImage = list.GetComponent<Image>();
            listImage.sprite = _panelSprite;
            listImage.type = Image.Type.Sliced;
            listImage.color = new Color(0f, 0f, 0f, 0.45f);
            if (list.GetComponent<RectMask2D>() == null) list.gameObject.AddComponent<RectMask2D>();
            var vlg = list.GetComponent<VerticalLayoutGroup>() ?? list.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;
            vlg.spacing = 10f;
            vlg.padding = new RectOffset(10, 10, 12, 12);

            SetRect(lobby.Find("CreateRoomButton"), new Vector2(0.5f, 0.5f), new Vector2(0f, -250f), new Vector2(420f, 80f));
            StyleButton(lobby.Find("CreateRoomButton"), font, Role.Primary, 38);

            var back = (RectTransform)lobby.Find("BackButton");
            back.anchorMin = back.anchorMax = Vector2.zero;
            back.pivot = Vector2.zero;
            back.anchoredPosition = new Vector2(48f, 48f);
            back.sizeDelta = new Vector2(260f, 84f);
            StyleButton(back, font, Role.Secondary, 40);
        }

        private static void StyleInput(Transform input, Font font)
        {
            var image = input.GetComponent<Image>();
            image.sprite = _panelSprite;
            image.type = Image.Type.Sliced;
            image.color = new Color(0.96f, 0.96f, 0.98f, 1f);

            var field = input.GetComponent<InputField>();
            var text = input.Find("Text").GetComponent<Text>();
            text.font = font;
            text.fontSize = 34;
            text.fontStyle = FontStyle.Bold;
            text.color = new Color(0.08f, 0.1f, 0.16f);
            text.alignment = TextAnchor.MiddleCenter;
            var textRect = text.rectTransform;
            textRect.offsetMin = new Vector2(16f, 6f);
            textRect.offsetMax = new Vector2(-16f, -6f);

            Transform placeholderTransform = input.Find("Placeholder");
            if (placeholderTransform == null)
            {
                var go = new GameObject("Placeholder", typeof(RectTransform));
                go.transform.SetParent(input, false);
                placeholderTransform = go.transform;
                go.AddComponent<Text>();
            }
            var placeholder = placeholderTransform.GetComponent<Text>();
            placeholder.font = font;
            placeholder.text = "Your name";
            placeholder.fontSize = 34;
            placeholder.fontStyle = FontStyle.Italic;
            placeholder.color = new Color(0.45f, 0.48f, 0.55f);
            placeholder.alignment = TextAnchor.MiddleCenter;
            placeholder.raycastTarget = false;
            var phRect = placeholder.rectTransform;
            phRect.anchorMin = Vector2.zero;
            phRect.anchorMax = Vector2.one;
            phRect.offsetMin = new Vector2(16f, 6f);
            phRect.offsetMax = new Vector2(-16f, -6f);
            field.placeholder = placeholder;
            field.textComponent = text;
        }

        // ---------- Result ----------

        private static void StyleResult(Font font)
        {
            Transform result = Object.FindFirstObjectByType<ResultView>(FindObjectsInactive.Include).transform;
            Transform panel = result.Find("ResultPanel");

            Transform card = panel.Find("Card");
            if (card == null)
            {
                var go = new GameObject("Card", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(panel, false);
                go.transform.SetAsFirstSibling();
                card = go.transform;
            }
            var cardImage = card.GetComponent<Image>();
            cardImage.sprite = _panelSprite;
            cardImage.type = Image.Type.Sliced;
            cardImage.color = new Color(0.04f, 0.05f, 0.09f, 0.78f);
            cardImage.raycastTarget = false;
            SetRect(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, 620f));

            var resultText = panel.Find("ResultText");
            StyleLabel(resultText, font, 96, FontStyle.Bold, Color.white, outline: true);
            var text = resultText.GetComponent<Text>();
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 30;
            text.resizeTextMaxSize = 96;
            text.alignment = TextAnchor.MiddleCenter;
            SetRect(resultText, new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), new Vector2(880f, 150f));

            Transform detail = panel.Find("DetailText");
            if (detail == null)
            {
                var go = new GameObject("DetailText", typeof(RectTransform), typeof(Text));
                go.transform.SetParent(panel, false);
                detail = go.transform;
            }
            StyleLabel(detail, font, 38, FontStyle.Bold, new Color(1f, 0.85f, 0.6f), outline: true);
            SetRect(detail, new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(880f, 56f));
            detail.GetComponent<Text>().raycastTarget = false;
            FitText(detail, 18, 38);
            var viewSo = new SerializedObject(result.GetComponent<ResultView>());
            viewSo.FindProperty("_detailText").objectReferenceValue = detail.GetComponent<Text>();
            viewSo.ApplyModifiedProperties();

            SetRect(panel.Find("RetryButton"), new Vector2(0.5f, 0.5f), new Vector2(0f, -50f), new Vector2(520f, 96f));
            SetRect(panel.Find("LobbyButton"), new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(520f, 96f));
            StyleButton(panel.Find("RetryButton"), font, Role.Primary, 44);
            StyleButton(panel.Find("LobbyButton"), font, Role.Secondary, 44);
        }

        private static void StyleHudCompanions()
        {
            var hud = Object.FindFirstObjectByType<GameHudView>(FindObjectsInactive.Include);
            var timer = Object.FindFirstObjectByType<MatchTimerView>(FindObjectsInactive.Include);
            Transform teleport = hud.transform.parent.Find("TeleportHud");

            var so = new SerializedObject(hud);
            SerializedProperty companions = so.FindProperty("_companions");
            companions.arraySize = 2;
            companions.GetArrayElementAtIndex(0).objectReferenceValue = timer.gameObject;
            companions.GetArrayElementAtIndex(1).objectReferenceValue = teleport.gameObject;
            so.ApplyModifiedProperties();

            var label = teleport.Find("TeleportText").GetComponent<Text>();
            label.fontSize = 18;
            label.fontStyle = FontStyle.Bold;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = 18;
            var rect = label.rectTransform;
            rect.sizeDelta = new Vector2(0f, 40f);
            rect.anchoredPosition = new Vector2(0f, 4f);
        }

        // ---------- Helpers ----------

        private enum Role { Primary, Secondary, Chip }

        private static void StyleButton(Transform buttonTransform, Font font, Role role, int fontSize)
        {
            var button = buttonTransform.GetComponent<Button>();
            var image = buttonTransform.GetComponent<Image>();
            image.sprite = _buttonSprite;
            image.type = Image.Type.Sliced;
            image.color = Color.white;
            image.pixelsPerUnitMultiplier = 1f;
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;

            Color normal, hover, pressed;
            switch (role)
            {
                case Role.Primary:
                    normal = new Color(0.90f, 0.42f, 0.08f); hover = new Color(1f, 0.55f, 0.18f); pressed = new Color(0.68f, 0.30f, 0.04f);
                    break;
                case Role.Chip:
                    normal = new Color(0.16f, 0.44f, 0.55f); hover = new Color(0.22f, 0.58f, 0.70f); pressed = new Color(0.10f, 0.30f, 0.40f);
                    break;
                default:
                    normal = new Color(0.20f, 0.24f, 0.33f); hover = new Color(0.31f, 0.37f, 0.50f); pressed = new Color(0.12f, 0.15f, 0.21f);
                    break;
            }

            var colors = button.colors;
            colors.normalColor = normal;
            colors.highlightedColor = hover;
            colors.selectedColor = hover;
            colors.pressedColor = pressed;
            colors.disabledColor = new Color(0.32f, 0.32f, 0.34f, 0.75f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;

            Text label = buttonTransform.GetComponentInChildren<Text>(true);
            StyleLabel(label.transform, font, fontSize, FontStyle.Bold, Color.white, outline: true);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = fontSize;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;
            var rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(14f, 6f);
            rect.offsetMax = new Vector2(-14f, -6f);
        }

        private static void StyleLabel(Transform target, Font font, int size, FontStyle style, Color color, bool outline)
        {
            var text = target.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;

            var shadow = target.GetComponent<Shadow>();
            if (outline && shadow == null) shadow = target.gameObject.AddComponent<Shadow>();
            if (shadow != null)
            {
                shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
                shadow.effectDistance = new Vector2(2f, -3f);
            }
        }

        private static void FitText(Transform target, int min, int max)
        {
            var text = target.GetComponent<Text>();
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = min;
            text.resizeTextMaxSize = max;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        private static void PlaceText(Transform target, Font font, int size, FontStyle style, Color color, float y, float width, float height)
        {
            StyleLabel(target, font, size, style, color, outline: true);
            var text = target.GetComponent<Text>();
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 16;
            text.resizeTextMaxSize = size;
            SetRect(target, new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(width, height));
        }

        private static void SetRect(Transform target, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)target;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
