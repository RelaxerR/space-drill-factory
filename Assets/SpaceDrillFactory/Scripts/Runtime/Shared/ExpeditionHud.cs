using System.Globalization;
using SpaceDrill.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpaceDrill.Runtime
{
    public sealed partial class ExpeditionHud : MonoBehaviour
    {
        static readonly Color Navy = new Color32(18, 43, 75, 255);
        static readonly Color Aqua = new Color32(119, 242, 255, 255);
        static readonly Color Gold = new Color32(255, 211, 89, 255);
        const int Width = 720, TrackWidth = 456;

        const float IdleStickAlpha = .08f;
        Canvas canvas;
        CanvasGroup stickGroup;
        RectTransform bar, progress, pointer, joystick, marker, market, legend;
        Transform sellPad;
        Image handle, mapIcon, symbol, track;
        Text layer, completed, cargo, wallet, action;
        HudAssets kit;
        Balance balance;
        GrayboxMovement movement;
        float soldTimer;
        long sold;
        long lastTick = -1;
        bool lastOverview;

        public void Initialize(Balance profile, GrayboxMovement controller, HudAssets assets, Transform saleTarget, FactoryInteraction interaction)
        {
            factory = interaction;
            movement = controller;
            balance = profile;
            kit = assets;
            sellPad = saleTarget;
            canvas = new GameObject("Expedition", typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            if (!EventSystem.current)
            {
                var events = new GameObject("Input", typeof(EventSystem), typeof(StandaloneInputModule));
                events.transform.SetParent(transform, false);
            }

            bar = Box(canvas.transform, "Instruments", 0, 0, Width, 192);
            completed = Counter("Layer", 0, 192, kit.LightCounter, kit.Bore, "", Navy, out layer);
            cargo = Counter("Cargo", 198, 186, kit.Counter, kit.Ice, "Рюкзак", Aqua, out _);
            wallet = Counter("Wallet", 390, 204, kit.Counter, kit.Coin, "Монеты", Gold, out _);
            var button = Graphic(bar, "Map", 600, 0, 120, 90, kit.Button);
            button.raycastTarget = true;
            mapIcon = Graphic(button.transform, "Icon", 30, 11, 60, 60, kit.Overview);
            var control = button.gameObject.AddComponent<Button>();
            control.targetGraphic = button;
            control.navigation = new Navigation { mode = Navigation.Mode.None };
            control.transition = Selectable.Transition.SpriteSwap;
            control.spriteState = new SpriteState { pressedSprite = kit.Pressed };
            control.onClick.AddListener(() =>
            {
                factory.Planning?.Cancel();
                movement.IsOverview = !movement.IsOverview;
            });

            var panel = Graphic(bar, "Action", 40, 98, 640, 94, kit.Card).transform;
            symbol = Graphic(panel, "Symbol", 15, 11, 72, 72, kit.Drill);
            action = Label(panel, "Hint", 95, 6, 520, 80, 32, Color.white);
            track = Graphic(panel, "Track", 126, 56, TrackWidth, 23, kit.Track);
            progress = Graphic(panel, "Depth", 126, 56, TrackWidth, 23, kit.Fill).rectTransform;
            pointer = Graphic(bar, "Direction", 55, 109, 72, 72, kit.Arrow).rectTransform;
            pointer.pivot = Vector2.one * .5f;
            pointer.anchoredPosition = new Vector2(91, -145);

            CreateControls();
            if (factory.Planning != null) CreateRelayGround();
            joystick = Graphic(canvas.transform, "Joystick", 0, 0, 1, 1, kit.Base).rectTransform;
            stickGroup = joystick.gameObject.AddComponent<CanvasGroup>();
            stickGroup.alpha = IdleStickAlpha;
            stickGroup.blocksRaycasts = false;
            joystick.anchorMin = joystick.anchorMax = Vector2.zero;
            joystick.pivot = Vector2.one * .5f;
            handle = Graphic(joystick, "Handle", 0, 0, 1, 1, kit.Handle);
            handle.rectTransform.anchorMin = handle.rectTransform.anchorMax = handle.rectTransform.pivot = Vector2.one * .5f;
            market = Pin("Market", 54, kit.Receiver);
            marker = Pin("Marker", 58, kit.Scientist);
            legend = Graphic(canvas.transform, "Legend", 0, 0, 584, 90, kit.Card).rectTransform;
            legend.anchorMin = legend.anchorMax = Vector2.zero;
            legend.pivot = new Vector2(.5f, 0);
            Graphic(legend, "Scientist", 18, 12, 66, 66, kit.Scientist);
            Label(legend, "You", 86, 6, 120, 76, 30, Color.white).text = "Вы";
            Graphic(legend, "Receiver", 226, 8, 74, 74, kit.Receiver);
            Label(legend, "Price", 306, 6, 248, 76, 28, Color.white).text = $"Лёд  +{balance.IcePrice} мон./шт.";
        }

        RectTransform Pin(string name, int size, Sprite sprite)
        {
            var pin = Graphic(canvas.transform, name, 0, 0, size, size, sprite).rectTransform;
            pin.anchorMin = pin.anchorMax = Vector2.zero;
            pin.pivot = Vector2.one * .5f;
            return pin;
        }

        Text Counter(string name, int x, int w, Sprite background, Sprite icon, string title, Color color, out Text caption)
        {
            var panel = Graphic(bar, name, x, 0, w, 90, background).transform;
            Graphic(panel, "Icon", 9, 14, 60, 60, icon);
            caption = Label(panel, "Title", 67, 8, w - 81, 30, 23, background == kit.LightCounter ? Navy : Color.white);
            caption.text = title;
            return Label(panel, "Value", 65, 32, w - 78, 48, 36, color);
        }

        public void Notify(GameEvent change)
        {
            if (change.Kind != GameEventKind.CargoSold && change.Kind != GameEventKind.RelaySold) return;
            if (soldTimer <= 0) sold = 0;
            sold += change.Coins;
            soldTimer = 1.6f;
        }

        public static string FormatCoins(long coins)
        {
            if (coins < 1000000) return coins.ToString(CultureInfo.InvariantCulture);
            // Truncate rather than suggesting a player can afford more than their balance.
            int unit = 0;
            long divisor = 1;
            while (coins / divisor >= 1000) { divisor *= 1000; unit++; }
            long tenths = coins / (divisor / 10);
            return (tenths / 10m).ToString("0.#", CultureInfo.InvariantCulture) + " KMBTPE"[unit];
        }

        void LateUpdate()
        {
            var safe = Screen.safeArea;
            float scale = Mathf.Max(.01f, Mathf.Min((safe.width - 16) / Width, safe.height / 900f));
            canvas.scaleFactor = scale;
            bar.anchoredPosition = new Vector2(safe.center.x / scale - Width / 2, (safe.yMax - Screen.height - 8) / scale);
            bool map = movement.IsOverview;
            marker.gameObject.SetActive(map);
            joystick.gameObject.SetActive(!map);
            legend.gameObject.SetActive(map);
            if (map)
            {
                legend.anchoredPosition = new Vector2(safe.center.x, safe.yMin + 24) / scale;
                marker.anchoredPosition = movement.MapPosition / scale;
                marker.localRotation = Quaternion.Euler(0, 0, movement.MapHeading);
                market.anchoredPosition = movement.OnMap(sellPad.position) / scale;
                market.gameObject.SetActive(Vector2.Distance(marker.anchoredPosition, market.anchoredPosition) > 53);
                return;
            }

            market.gameObject.SetActive(false);
            var stick = movement.Stick;
            float radius = stick.Radius / scale;
            joystick.anchoredPosition = stick.Center / scale;
            joystick.sizeDelta = Vector2.one * (2 * radius);
            stickGroup.alpha = stick.Pointer.HasValue ? 1f : movement.Planning ? .45f : IdleStickAlpha;
            handle.sprite = stick.Pointer.HasValue ? kit.Grip : kit.Handle;
            handle.rectTransform.sizeDelta = Vector2.one * (1.1f * radius);
            handle.rectTransform.anchoredPosition = stick.Axis * (.45f * radius);
        }

        public void Refresh(WorldState state, int index, bool selling, bool pickingUp, Vector3 direction, float dt, string goal)
        {
            soldTimer -= dt;
            bool map = movement.IsOverview;
            if (state.Tick == lastTick && lastOverview == map) return;
            lastTick = state.Tick;
            lastOverview = map;
            layer.text = $"Слой {state.LayerId}";
            completed.text = $"{state.CompletedCount}/{BoreRing.Count}";
            cargo.text = $"{state.BackpackCount}/{state.BackpackCapacity}";
            wallet.text = FormatCoins(state.Coins);
            mapIcon.sprite = map ? kit.Close : kit.Overview;
            bool loaded = state.BackpackCount > 0;
            bool clearing = state.CompletedCount == BoreRing.Count && !loaded;
            bool done = clearing && direction == Vector3.zero;
            bool full = state.BackpackCount >= state.BackpackCapacity;
            bool guide = !movement.Planning && direction != Vector3.zero && !map && !pickingUp && (index < 0 || full) && (!selling || !loaded && soldTimer <= 0) && !done;
            pointer.gameObject.SetActive(guide);
            pointer.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.z, direction.x) * Mathf.Rad2Deg);
            symbol.gameObject.SetActive(!guide);
            bool drilling = index >= 0 && !map && !movement.Planning;
            action.rectTransform.anchoredPosition = new Vector2(95, drilling ? -5 : -6);
            action.rectTransform.sizeDelta = new Vector2(520, drilling ? 50 : 80);
            track.gameObject.SetActive(drilling);
            float depth = drilling ? (float)state.Bores[index].Depth / state.Bores[index].TargetDepth : 0;
            progress.gameObject.SetActive(depth > 0);
            progress.sizeDelta = new Vector2(TrackWidth * depth, 23);

            if (map) Hint(kit.Overview, $"Пауза    •    Кольцо    •    v{Application.version}");
            else if (pickingUp) Hint(kit.Pickup, "Подбираем лёд…");
            else if (selling && soldTimer > 0) Hint(kit.Coin, $"Продажа льда    +{FormatCoins(sold)} мон.");
            else if (selling && loaded) Hint(kit.Receiver, "Выгрузка льда");
            else if (full) action.text = $"Рюкзак заполнен • К приёмнику {direction.magnitude:0} м";
            else if (drilling)
            {
                var bore = state.Bores[index];
                int percent = (int)(100L * bore.Depth / bore.TargetDepth);
                Hint(kit.Drill, bore.Blocked ? "Выход заполнен. Заберите лёд"
                    : $"Скважина {index + 1}    •    Бурение {percent}%");
            }
            else if (done) Hint(kit.Complete, "Кольцо пройдено!");
            else if (direction == Vector3.zero)
                Hint(kit.AutoDrill, goal ?? "Работают автобуры");
            else if (goal != null) action.text = $"{goal}    •    {direction.magnitude:0} м";
            else if (loaded) action.text = $"Несите лёд на продажу    {direction.magnitude:0} м";
            else if (clearing) action.text = $"Заберите лёд    {direction.magnitude:0} м";
            else action.text = $"Идите к скважине    {direction.magnitude:0} м";
            RefreshControls(state, map);
        }

        void Hint(Sprite icon, string message)
        {
            symbol.sprite = icon;
            action.text = message;
        }

        static RectTransform Box(Transform parent, string name, int x, int y, int w, int h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        static Image Graphic(Transform parent, string name, int x, int y, int w, int h, Sprite sprite)
        {
            var image = Box(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            if (sprite.border != Vector4.zero)
            {
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = h < 40 ? 3.5f : 1.6f;
            }
            else image.preserveAspect = true;
            return image;
        }

        Text Label(Transform parent, string name, int x, int y, int w, int h, int size, Color color)
        {
            var label = Box(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
            label.font = kit.Font;
            label.fontSize = size;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 16;
            label.resizeTextMaxSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }
    }
}
