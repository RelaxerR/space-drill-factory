using SpaceDrill.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceDrill.Runtime
{
    public sealed partial class ExpeditionHud
    {
        sealed class Command
        {
            public Button Button;
            public bool Visible;
            public Text Caption;
            public Image Icon;

            public void Show(Sprite icon, string caption, bool enabled = true)
            {
                Icon.sprite = icon;
                Caption.text = caption;
                Button.interactable = enabled;
                Visible = true;
            }
        }

        FactoryInteraction factory;
        Command purchase, sell, speed, forward, reverse, disconnect, cancel;
        Command[] controls;
        Command addRelay, routeRelay, applyRelay, closeRelay, stopRelay;
        Image relayGround;

        void CreateControls()
        {
            purchase = Control("Purchase", 96, 528, () => factory.Pay(factory.Kind));
            sell = Control("Sell", 8, 348, factory.Sell);
            speed = Control("Speed", 364, 348, () => factory.Pay(PurchaseKind.DrillSpeed));
            cancel = Control("Cancel", 364, 348, factory.Cancel);
            forward = Control("Forward", 0, 268, () => factory.Route(RelayDirection.Forward));
            reverse = Control("Reverse", 274, 220, () => factory.Route(RelayDirection.Back));
            disconnect = Control("Disconnect", 500, 220, () => factory.Route(RelayDirection.Off));
            addRelay = Control("PlaceRelay", 8, 348, () =>
            {
                factory.Cancel();
                factory.Planning.BeginPlacement();
            }, 302);
            routeRelay = Control("PlanRoute", 364, 348, () =>
            {
                factory.Cancel();
                factory.Planning.BeginRoute();
            }, 302);
            applyRelay = Control("ConfirmRelay", 8, 348, () => factory.Planning.Confirm());
            closeRelay = Control("CancelRelay", 364, 348, () => factory.Planning.Cancel());
            stopRelay = Control("StopRelay", 8, 348, () => factory.Planning.Stop(), 302);
            controls = new[] { purchase, sell, speed, cancel, forward, reverse, disconnect,
                addRelay, routeRelay, applyRelay, closeRelay, stopRelay };
        }

        Command Control(string key, int x, int width, UnityEngine.Events.UnityAction callback, int y = 201)
        {
            var background = Graphic(bar, key, x, y, width, 94, kit.Button);
            background.raycastTarget = true;
            var button = background.gameObject.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.targetGraphic = background;
            button.onClick.AddListener(callback);
            return new Command
            {
                Button = button,
                Icon = Graphic(background.transform, "Icon", 14, 13, 56, 56, kit.Coin),
                Caption = Label(background.transform, "Caption", 72, 6, width - 92, 72, 26, Navy)
            };
        }

        void RefreshControls(WorldState state, bool map)
        {
            foreach (var command in controls) command.Visible = false;
            bool editing = !map && factory.Planning != null && factory.Planning.Editing != RelayPlanning.Mode.None;
            if (relayGround) relayGround.gameObject.SetActive(editing);
            if (editing)
                DescribePlanning(factory.Planning);
            else if (!map)
            {
                if (factory.Kind != PurchaseKind.None) DescribeControls(state);
                if (factory.Planning != null) DescribeRelayActions(state, factory.Planning);
            }
            foreach (var command in controls)
                if (command.Button.gameObject.activeSelf != command.Visible)
                    command.Button.gameObject.SetActive(command.Visible);
        }

        void DescribeControls(WorldState state)
        {
            int index = factory.Slot;
            if (factory.Kind == PurchaseKind.Backpack && state.Shop.BackpackMaxed)
            {
                purchase.Show(kit.Pickup, $"Рюкзак • максимум {state.BackpackCapacity}", false);
                return;
            }

            var offer = factory.Current;
            if (!offer.Owned)
            {
                Sprite icon;
                string title;
                if (factory.Kind == PurchaseKind.Backpack)
                {
                    icon = kit.Pickup;
                    title = $"Рюкзак с {state.BackpackCapacity} до {balance.BackpackSizes[index]}";
                }
                else if (factory.AtRobot)
                {
                    icon = kit.Robot;
                    title = $"Робот {index + 1}";
                }
                else
                {
                    icon = kit.AutoDrill;
                    title = $"Автобур №{index + 1}";
                    int pending = state.Shop.StrandedDrill(state);
                    if (pending >= 0 && offer.Paid == 0)
                    {
                        offer = state.Shop.Get(PurchaseKind.Drill, pending);
                        title = "Перенести взнос";
                    }
                }
                purchase.Show(icon, PaymentText(title, offer, state.Coins), state.Coins > 0 || factory.Paying);
                return;
            }

            if (factory.AtDrill)
            {
                long refund = state.Shop.Refund(index);
                sell.Show(kit.Sell, $"{(factory.ConfirmSale ? "Подтвердить" : "Продать")}\n+{refund} мон.");
                if (factory.ConfirmSale) cancel.Show(kit.Close, "Отмена");
                else
                {
                    string effect = $"Все буры ×{balance.DrillFactor:0.##}";
                    var upgrade = state.Shop.Get(PurchaseKind.DrillSpeed, 0);
                    speed.Show(kit.Upgrade, upgrade.Owned ? effect + "\nМаксимум" :
                        PaymentText(effect, upgrade, state.Coins), !upgrade.Owned && (state.Coins > 0 || factory.Paying));
                }
                return;
            }

            if (factory.Planning != null) return;
            var relay = state.Relays.Get(index);
            bool toNext = relay.Direction == RelayDirection.Forward;
            forward.Show(index == 0 ? kit.Robot : kit.Receiver, index == 0 ? "К роботу 2" : "К приёмнику", !toNext);
            if (index == 1) reverse.Show(kit.Cycle, "К №1", relay.Direction != RelayDirection.Back);
            disconnect.Show(kit.Close, "Стоп", relay.Direction != RelayDirection.Off);
            if (state.BackpackCount >= state.BackpackCapacity) return;
            pointer.gameObject.SetActive(false);
            symbol.gameObject.SetActive(true);
            string reason = relay.Cycle ? "Цикл" : relay.Direction == RelayDirection.Off ? "Задайте путь"
                : relay.Broken ? "Обрыв пути" : relay.Blocked ? "Затор"
                : index == 0 ? "К роботу 2" : "К приёмнику";
            Hint(relay.Cycle ? kit.Cycle : relay.Broken ? kit.Broken : kit.Queue,
                $"Робот {index + 1}   •   {relay.Count}/{balance.RobotCapacity}   •   {reason}");
        }

        void CreateRelayGround()
        {
            relayGround = new GameObject("RelayGround", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            relayGround.transform.SetParent(canvas.transform, false);
            relayGround.transform.SetAsFirstSibling();
            relayGround.rectTransform.anchorMin = Vector2.zero;
            relayGround.rectTransform.anchorMax = Vector2.one;
            relayGround.rectTransform.offsetMin = relayGround.rectTransform.offsetMax = Vector2.zero;
            relayGround.color = Color.clear;
            relayGround.canvasRenderer.cullTransparentMesh = false;
            relayGround.gameObject.SetActive(false);
            relayGround.gameObject.AddComponent<RelayGroundInput>().Select = screen =>
            {
                if (!movement.PlanningJoystickArea(screen)) factory.Planning.Select(screen);
            };
        }

        void DescribePlanning(RelayPlanning planner)
        {
            Hint(kit.Robot, planner.Hint());
            closeRelay.Show(kit.Close, "Отмена");
            if (planner.Editing != RelayPlanning.Mode.Source)
                applyRelay.Show(planner.Editing == RelayPlanning.Mode.Placement ? kit.Robot : kit.Arrow,
                    planner.Editing == RelayPlanning.Mode.Placement ? "Поставить" : "Связать",
                    planner.HasChoice && planner.Valid);
            if (planner.CanStop) stopRelay.Show(kit.Broken, "Разорвать связь");
        }

        void DescribeRelayActions(WorldState state, RelayPlanning planner)
        {
            if (!planner.Available) return;
            int slot = planner.OfferSlot;
            var offer = state.Shop.Get(PurchaseKind.Robot, slot);
            bool pending = slot < state.Relays.Count;
            string place = pending ? "Перенести место" : $"Место робота {slot + 1}";
            addRelay.Show(kit.Robot, $"{place}\n{FormatCoins(offer.Price - offer.Paid)} мон.",
                slot < RelayNetwork.PlacementLimit);
            if (state.Relays.Count > 0) routeRelay.Show(kit.Arrow, "Выбрать маршрут");

            if (!factory.AtRobot || state.BackpackCount >= state.BackpackCapacity) return;
            var relay = state.Relays.Get(factory.Slot);
            if (factory.Current.Owned)
            {
                string status = !relay.Target.HasValue ? "Укажите цель" :
                    relay.Blocked ? "Затор" : relay.RouteIssue != RelayIssue.None
                    ? RelayPlanning.IssueText(relay.RouteIssue) : RelayPlanning.Name(relay.Target.Value);
                pointer.gameObject.SetActive(false);
                symbol.gameObject.SetActive(true);
                Hint(kit.Queue, $"Робот {factory.Slot + 1} • {relay.Count}/{balance.RobotCapacity} • {status}");
            }
        }

        string PaymentText(string title, Offer offer, long coins)
        {
            long left = offer.Price - offer.Paid;
            string hint = coins < left ? $"Нужно ещё {FormatCoins(left - coins)}" :
                factory.Paying ? $"Осталось {FormatCoins(left)}" : $"Внести {FormatCoins(left)}";
            return $"{title}  •  {FormatCoins(offer.Paid)}/{FormatCoins(offer.Price)}\n{hint} мон.";
        }
    }
}
