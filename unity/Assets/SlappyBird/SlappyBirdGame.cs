using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SlappyBird
{
    public sealed class SlappyBirdGame : MonoBehaviour
    {
        private enum ScreenState { License, Ready, Flying, Finished }

        private static readonly Color Background = new Color32(15, 17, 32, 255);
        private static readonly Color Card = new Color32(30, 35, 55, 255);
        private static readonly Color BrightText = new Color32(242, 246, 255, 255);
        private static readonly Color MutedText = new Color32(174, 187, 210, 255);
        private static readonly Color Accent = new Color32(194, 242, 138, 255);

        private ScreenState state;
        private Font font;
        private RectTransform canvas;
        private RectTransform scene;
        private RectTransform arena;
        private RectTransform lockScreen;
        private RectTransform roundMessage;
        private InputField licenseCode;
        private Text licenseMessage;
        private Text roundTitle;
        private Text roundHint;
        private Text scoreLabel;
        private Button retryButton;
        private Button changeLicense;
        private FlightRun flight;
        private int bestScore;

        private void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (GetComponent<Camera>() is Camera sceneCamera)
            {
                sceneCamera.backgroundColor = Background;
            }

            var canvasObject = new GameObject("SlappyBird UI", typeof(RectTransform), typeof(Canvas),
                typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            canvas = (RectTransform)canvasObject.transform;
            scene = Ui.Rect(canvas, "Frame", 0, 0, 960, 640);
            scene.anchorMin = scene.anchorMax = new Vector2(0.5f, 0.5f);
            scene.pivot = new Vector2(0.5f, 0.5f);
            scene.anchoredPosition = Vector2.zero;
            Ui.Fill(scene, Background);

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                new GameObject("Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            }

            Ui.Label(scene, font, "SlappyBird", 40, 20, 270, 47, 34, BrightText, bold: true);
            scoreLabel = Ui.Label(scene, font, "Skor 0   /   En iyi 0", 320, 24, 320, 40, 19,
                Accent, TextAnchor.MiddleCenter, bold: true);
            changeLicense = Ui.Button(scene, font, "Lisansı değiştir", 750, 26, 170, 38, Card, BrightText);
            changeLicense.onClick.AddListener(ShowLicense);

            arena = Ui.Rect(scene, "Flight area", 40, 86, 880, 480);
            arena.gameObject.AddComponent<RectMask2D>();
            flight = new FlightRun(arena);

            Ui.Label(scene, font, "Boşluk, fare tıklaması veya dokunma ile yüksel", 40, 576, 880, 36,
                18, MutedText, TextAnchor.MiddleCenter);

            BuildRoundMessage();
            BuildLicenseScreen();
            ShowLicense();
            ResizeFrame();
        }

        private void Update()
        {
            ResizeFrame();

            bool spacePressed = Keyboard.current?.spaceKey.wasPressedThisFrame == true;
            bool flyPressed = spacePressed || FlightAreaPressed();

            switch (state)
            {
                case ScreenState.Ready:
                    if (flyPressed)
                    {
                        StartRound();
                    }
                    break;

                case ScreenState.Flying:
                    if (flyPressed)
                    {
                        flight.Flap();
                    }

                    int previousScore = flight.Score;
                    if (!flight.Tick(Mathf.Min(Time.deltaTime, 0.05f)))
                    {
                        FinishRound();
                        UpdateScore();
                    }
                    else if (flight.Score != previousScore)
                    {
                        UpdateScore();
                    }
                    break;

                case ScreenState.Finished:
                    if (spacePressed)
                    {
                        StartRound();
                    }
                    break;
            }
        }

        private void ResizeFrame()
        {
            float scale = Mathf.Min(canvas.rect.width / 960f, canvas.rect.height / 640f);
            scene.localScale = new Vector3(scale, scale, 1f);
        }

        private bool FlightAreaPressed()
        {
            if (state != ScreenState.Ready && state != ScreenState.Flying)
            {
                return false;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame &&
                RectTransformUtility.RectangleContainsScreenPoint(arena, mouse.position.ReadValue()))
            {
                return true;
            }

            Touchscreen touch = Touchscreen.current;
            return touch != null && touch.primaryTouch.press.wasPressedThisFrame &&
                RectTransformUtility.RectangleContainsScreenPoint(arena, touch.primaryTouch.position.ReadValue());
        }

        private void BuildRoundMessage()
        {
            roundMessage = Ui.Rect(arena, "Round message", 250, 142, 380, 196);
            Ui.Fill(roundMessage, Card);
            roundTitle = Ui.Label(roundMessage, font, "", 18, 30, 344, 42, 30, BrightText,
                TextAnchor.MiddleCenter, bold: true);
            roundHint = Ui.Label(roundMessage, font, "", 18, 83, 344, 34, 18, MutedText, TextAnchor.MiddleCenter);
            retryButton = Ui.Button(roundMessage, font, "Yeniden oyna", 97, 128, 186, 42, Accent, Background);
            retryButton.onClick.AddListener(StartRound);
        }

        private void BuildLicenseScreen()
        {
            lockScreen = Ui.Rect(scene, "License screen", 0, 0, 960, 640);
            Ui.Fill(lockScreen, new Color32(8, 10, 21, 193), true);

            RectTransform card = Ui.Rect(lockScreen, "License card", 240, 138, 480, 356);
            Ui.Fill(card, Card);
            Ui.Fill(Ui.Rect(card, "Accent line", 0, 0, 480, 4), Accent);
            Ui.Label(card, font, "SlappyBird", 34, 26, 412, 51, 36, BrightText, bold: true);
            Ui.Label(card, font, "Oynamak için lisans kodunu gir.", 34, 82, 412, 34, 21, MutedText);
            Ui.Label(card, font, "Lisans kodu", 34, 139, 412, 28, 17, BrightText, bold: true);

            RectTransform field = Ui.Rect(card, "License code", 34, 174, 412, 52);
            Image fieldImage = Ui.Fill(field, Background, true);
            Text value = Ui.Label(field, font, "", 14, 2, 384, 48, 20, BrightText);
            Text placeholder = Ui.Label(field, font, "Kodu gir", 14, 2, 384, 48, 20, MutedText);
            licenseCode = field.gameObject.AddComponent<InputField>();
            licenseCode.targetGraphic = fieldImage;
            licenseCode.textComponent = value;
            licenseCode.placeholder = placeholder;
            licenseCode.characterLimit = 64;
            licenseCode.lineType = InputField.LineType.SingleLine;
            licenseCode.caretColor = BrightText;
            licenseCode.customCaretColor = true;
            licenseCode.onValueChanged.AddListener(_ => licenseMessage.text = "");

            licenseMessage = Ui.Label(card, font, "", 34, 234, 412, 33, 17, new Color32(255, 166, 168, 255));
            Button validate = Ui.Button(card, font, "Lisansı doğrula", 34, 284, 412, 45, Accent, Background);
            validate.onClick.AddListener(ValidateLicense);
        }

        private void ShowLicense()
        {
            state = ScreenState.License;
            lockScreen.gameObject.SetActive(true);
            roundMessage.gameObject.SetActive(false);
            changeLicense.gameObject.SetActive(false);
            flight.Reset();
            UpdateScore();
            licenseMessage.text = "";
            licenseCode.SetTextWithoutNotify("");
            licenseCode.ActivateInputField();
        }

        private void ValidateLicense()
        {
            LicenseDecision decision = DemoLicenses.Validate(licenseCode.text, DateTimeOffset.UtcNow);
            if (decision != LicenseDecision.Accepted)
            {
                licenseMessage.text = decision == LicenseDecision.Missing
                    ? "Lisans kodunu gir."
                    : "Bu lisans kodu kabul edilmedi.";
                return;
            }

            state = ScreenState.Ready;
            lockScreen.gameObject.SetActive(false);
            changeLicense.gameObject.SetActive(true);
            roundMessage.gameObject.SetActive(true);
            retryButton.gameObject.SetActive(false);
            roundTitle.text = "Uçuşa hazır";
            roundHint.text = "Başlamak için boşluğa bas veya dokun.";
        }

        private void StartRound()
        {
            flight.Reset();
            flight.Flap();
            state = ScreenState.Flying;
            roundMessage.gameObject.SetActive(false);
            changeLicense.gameObject.SetActive(false);
            UpdateScore();
        }

        private void FinishRound()
        {
            state = ScreenState.Finished;
            bestScore = Mathf.Max(bestScore, flight.Score);
            changeLicense.gameObject.SetActive(true);
            roundMessage.gameObject.SetActive(true);
            retryButton.gameObject.SetActive(true);
            roundTitle.text = "Tur bitti";
            roundHint.text = $"Skor {flight.Score}   /   En iyi {bestScore}";
        }

        private void UpdateScore() => scoreLabel.text = $"Skor {flight.Score}   /   En iyi {bestScore}";
    }

    internal static class Ui
    {
        public static RectTransform Rect(Transform parent, string name, float left, float top,
            float width, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(left, -top);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static Image Fill(RectTransform rect, Color color, bool raycast = false)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        public static Text Label(Transform parent, Font font, string value, float left, float top, float width,
            float height, int size, Color color, TextAnchor alignment = TextAnchor.MiddleLeft, bool bold = false)
        {
            Text label = Rect(parent, value.Length == 0 ? "Label" : value, left, top, width, height)
                .gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = alignment;
            label.color = color;
            label.text = value;
            label.raycastTarget = false;
            return label;
        }

        public static Button Button(Transform parent, Font font, string label, float left, float top,
            float width, float height, Color background, Color foreground)
        {
            RectTransform rect = Rect(parent, label + " button", left, top, width, height);
            Image image = Fill(rect, background, true);
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Label(rect, font, label, 0, 0, width, height, 18, foreground, TextAnchor.MiddleCenter, true);
            return button;
        }
    }
}
