using SpaceDrill.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpaceDrill.Runtime
{
    public sealed class ExpeditionHud : MonoBehaviour
    {
        static readonly Color Navy = new Color32(11, 34, 60, 247);
        static readonly Color Aqua = new Color32(114, 241, 255, 255);
        static readonly Color Gold = new Color32(255, 205, 79, 255);
        RectTransform bar, pointer, progress;
        Text layer, cargo, wallet, toggle, action;
        Font font;
        Balance balance;
        GrayboxMovement movement;
        float soldTimer;
        long sold;
        long lastTick = -1;
        bool lastOverview;

        public void Initialize(Balance profile, GrayboxMovement controller)
        {
            movement = controller;
            balance = profile;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = new GameObject("Expedition", typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            if (!EventSystem.current)
            {
                var events = new GameObject("Input", typeof(EventSystem), typeof(StandaloneInputModule));
                events.transform.SetParent(transform, false);
            }

            bar = Panel(canvas.transform, "Instruments", 0, 0, 720, 180, Navy);
            layer = Label(bar, "Layer", 16, 8, 176, 80, 27, Color.white);
            cargo = Label(bar, "Cargo", 194, 8, 166, 80, 27, Aqua);
            wallet = Label(bar, "Wallet", 364, 8, 176, 80, 27, Gold);
            var button = Panel(bar, "Map", 552, 15, 150, 66, Aqua);
            toggle = Label(button, "Toggle", 0, 0, 150, 66, 26, Navy);
            var control = button.gameObject.AddComponent<Button>();
            control.targetGraphic = button.GetComponent<Image>();
            control.navigation = new Navigation { mode = Navigation.Mode.None };
            control.onClick.AddListener(() => movement.IsOverview = !movement.IsOverview);

            Panel(bar, "Divider", 24, 95, 672, 2, new Color32(50, 78, 98, 255));
            action = Label(bar, "Action", 74, 99, 620, 70, 29, Color.white);
            progress = Panel(bar, "Depth", 0, 173, 720, 7, Aqua);
            pointer = Box(bar, "Direction", 41, 134, 0, 0);
            Panel(pointer, "Stem", -3, -16, 6, 34, Gold);
            Panel(pointer, "Left", 0, -20, 6, 23, Gold).localRotation = Quaternion.Euler(0, 0, -45);
            Panel(pointer, "Right", -4, -16, 6, 23, Gold).localRotation = Quaternion.Euler(0, 0, 45);
        }

        public void Notify(GameEvent change)
        {
            if (change.Kind != GameEventKind.CargoSold) return;
            if (soldTimer <= 0) sold = 0;
            sold += change.Coins;
            soldTimer = 1.6f;
        }

        public void Refresh(WorldState state, int index, bool selling, bool pickingUp, Vector3 direction, float dt)
        {
            var safe = Screen.safeArea;
            float scale = Mathf.Min((safe.width - 16) / 720f, safe.height / 820f);
            bar.localScale = Vector3.one * Mathf.Max(.01f, scale);
            bar.anchoredPosition = new Vector2(safe.center.x - 360 * scale, safe.yMax - Screen.height - 10);

            soldTimer -= dt;
            bool map = movement.IsOverview;
            if (state.Tick == lastTick && lastOverview == map) return;
            lastTick = state.Tick;
            lastOverview = map;
            layer.text = $"Слой {state.LayerId}\n{state.CompletedCount} / {BoreRing.Count}";
            cargo.text = $"Рюкзак\n{state.BackpackCount} / {balance.BackpackCapacity}";
            wallet.text = $"Монеты\n{state.Coins}";
            toggle.text = map ? "К игре" : "Карта";
            bool loaded = state.BackpackCount > 0;
            bool clearing = state.CompletedCount == BoreRing.Count && !loaded;
            bool done = clearing && direction == Vector3.zero;
            bool guide = !map && !pickingUp && index < 0 && (!selling || !loaded && soldTimer <= 0) && !done;
            pointer.gameObject.SetActive(guide);
            pointer.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg);
            action.alignment = guide ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            progress.localScale = new Vector3(index < 0 || map ? 0 : (float)state.Bores[index].Depth / balance.Depth, 1, 1);
            if (map) action.text = "Обзор кольца    /    Пауза";
            else if (pickingUp) action.text = "Подбираем лёд…";
            else if (selling && soldTimer > 0) action.text = $"Продажа льда    +{sold} мон.";
            else if (selling && loaded) action.text = "Выгрузка льда";
            else if (index >= 0)
            {
                var bore = state.Bores[index];
                int percent = (int)(100L * bore.Depth / balance.Depth);
                action.text = bore.Blocked ? "Выход заполнен. Заберите лёд"
                    : $"Скважина {index + 1}    /    Бурение {percent}%";
            }
            else if (loaded) action.text = $"Несите лёд на продажу    {direction.magnitude:0} м";
            else if (done) action.text = "Кольцо пройдено!";
            else if (clearing) action.text = $"Заберите лёд    {direction.magnitude:0} м";
            else action.text = $"Идите к скважине    {direction.magnitude:0} м";
        }

        static RectTransform Box(Transform parent, string name, int x, int y, int w, int h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        static RectTransform Panel(Transform parent, string name, int x, int y, int w, int h, Color color)
        {
            var rect = Box(parent, name, x, y, w, h);
            rect.gameObject.AddComponent<Image>().color = color;
            return rect;
        }

        Text Label(Transform parent, string name, int x, int y, int w, int h, int size, Color color)
        {
            var label = Box(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }
    }
}
