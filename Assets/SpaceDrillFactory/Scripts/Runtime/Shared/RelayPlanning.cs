using SpaceDrill.Core;
using UnityEngine;

namespace SpaceDrill.Runtime
{
    sealed class RelayPlanning
    {
        internal enum Mode { None, Placement, Source, Target }
        public const float Footprint = RelayNetwork.FootprintDiameter * .5f;
        static readonly Plane Ground = new(Vector3.up, Vector3.zero);
        readonly WorldState state;
        readonly Transform scientist, receiver, salePad;
        readonly Transform[] bores;
        readonly Camera camera;
        readonly float shoreRadius;
        int slot;
        RelayPlacement? placement;
        RelayLink? link;
        RelayPosition? point;
        RelayEndpoint? source, target;
        RelayIssue issue;

        public Mode Editing { get; private set; }
        public RelayPosition? Point => point;
        public RelayEndpoint? Source => source;
        public RelayEndpoint? Target => target;
        public bool Valid => issue == RelayIssue.None;
        public float Range => state.Relays.Range;
        public bool HasChoice => Editing == Mode.Placement ? point.HasValue : target.HasValue;
        public bool Available { get; private set; }
        public bool CanStop => source.HasValue && (source.Value.Kind == RelayEndpointKind.Bore
            ? state.Relays.BoreTarget(source.Value.Index).HasValue
            : state.Relays.Get(source.Value.Index).Target.HasValue);
        public int OfferSlot
        {
            get
            {
                for (int i = 0; i < state.Relays.Count; i++)
                    if (!state.Shop.Get(PurchaseKind.Robot, i).Owned) return i;
                return state.Relays.Count;
            }
        }

        public RelayPlanning(WorldState world, Transform[] ring, Transform hero,
            Transform intake, Transform sale, Camera view, float boundary)
        {
            state = world;
            bores = ring;
            scientist = hero;
            receiver = intake;
            salePad = sale;
            camera = view;
            shoreRadius = boundary;
        }

        public void Unlock()
        {
            if (Available) return;
            for (int i = 0; i < bores.Length; i++)
                if (state.Shop.Get(PurchaseKind.Drill, i).Owned)
                {
                    Available = true;
                    return;
                }
        }

        public void BeginPlacement()
        {
            Reset();
            slot = OfferSlot;
            Editing = Mode.Placement;
        }

        public void BeginRoute()
        {
            Reset();
            Editing = Mode.Source;
        }

        public void Stop()
        {
            if (!source.HasValue) return;
            link = new RelayLink(source.Value, null);
            Reset();
        }

        public void Cancel()
        {
            Reset();
            placement = null;
            link = null;
        }

        void Reset()
        {
            Editing = Mode.None;
            point = null;
            source = null;
            target = null;
            issue = RelayIssue.None;
        }

        public void Read(out RelayPlacement? nextPlacement, out RelayLink? nextLink)
        {
            nextPlacement = placement;
            nextLink = link;
            placement = null;
            link = null;
        }

        public void Select(Vector2 screen)
        {
            if (Editing == Mode.Placement)
            {
                var ray = camera.ScreenPointToRay(screen);
                if (!Ground.Raycast(ray, out float distance)) return;
                point = Position(ray.GetPoint(distance));
                Refresh();
                return;
            }

            var endpoint = NearestEndpoint(screen, Editing == Mode.Source);
            if (Editing == Mode.Source && endpoint.HasValue)
            {
                source = endpoint;
                Editing = Mode.Target;
            }
            else if (Editing == Mode.Target)
            {
                target = endpoint;
                Refresh();
            }
        }

        public void Refresh()
        {
            if (Editing == Mode.Placement && point.HasValue)
                issue = (World(point.Value) - scientist.position).sqrMagnitude < 1f ? RelayIssue.Occupied :
                    state.Relays.PreviewPlacement(state, slot, point.Value);
            else if (Editing == Mode.Target && source.HasValue && target.HasValue)
                issue = state.Relays.PreviewRoute(state, source.Value, target.Value);
        }

        public void Confirm()
        {
            Refresh();
            if (!HasChoice || !Valid) return;
            if (Editing == Mode.Placement) placement = new RelayPlacement(slot, point.Value);
            if (Editing == Mode.Target) link = new RelayLink(source.Value, target);
            Reset();
        }

        RelayEndpoint? NearestEndpoint(Vector2 screen, bool choosingSource)
        {
            float limit = Mathf.Clamp(Screen.safeArea.width * .065f, 20, 68);
            RelayEndpoint? nearest = null;
            if (choosingSource)
            {
                for (int i = 0; i < bores.Length; i++)
                    Consider(new RelayEndpoint(RelayEndpointKind.Bore, i), .3f);
            }
            else
            {
                Consider(new RelayEndpoint(RelayEndpointKind.Receiver), .45f);
            }

            for (int i = 0; i < state.Relays.Count; i++)
                if (state.Shop.Get(PurchaseKind.Robot, i).Owned)
                    Consider(new RelayEndpoint(RelayEndpointKind.Robot, i), .6f);
            return nearest;

            void Consider(RelayEndpoint endpoint, float height)
            {
                var projected = camera.WorldToScreenPoint(World(endpoint) + Vector3.up * height);
                float distance = Vector2.Distance(projected, screen);
                if (projected.z <= 0 || distance >= limit) return;
                limit = distance;
                nearest = endpoint;
            }
        }

        public Vector3 World(RelayEndpoint endpoint) => endpoint.Kind switch
        {
            RelayEndpointKind.Bore => bores[endpoint.Index].position,
            RelayEndpointKind.Robot => World(state.Relays.Get(endpoint.Index).Position),
            _ => receiver.position
        };

        public bool FitsScene(RelayPosition position)
        {
            var world = new Vector2(position.X, position.Z);
            if (world.sqrMagnitude > Mathf.Pow(shoreRadius - Footprint, 2)) return false;
            if (Overlaps(world, receiver.position, GameBootstrap.ReceiverRadius)) return false;
            foreach (var bore in bores)
                if (Overlaps(world, bore.position, GameBootstrap.PickupRadius)) return false;

            // Reserve the sell pad and the approach from the lagoon side.
            var approach = salePad.position;
            approach.z = Mathf.Clamp(world.y, approach.z - 2.25f, approach.z);
            return !Overlaps(world, approach, GameBootstrap.SalePadRadius);
        }

        static bool Overlaps(Vector2 world, Vector3 center, float zone)
        {
            float clearance = zone + Footprint;
            return (world - new Vector2(center.x, center.z)).sqrMagnitude < clearance * clearance;
        }

        public string Hint()
        {
            if (source.HasValue && source.Equals(target)) return "Нельзя выбрать себя";
            if (!Valid) return IssueText(issue);
            return Editing switch
            {
                Mode.Placement when !point.HasValue => "Коснитесь земли, чтобы выбрать место",
                Mode.Placement => "Место доступно • Подтвердите установку",
                Mode.Source => "Выберите скважину или робота",
                Mode.Target when target.HasValue => $"{Name(source.Value)} → {Name(target.Value)}",
                _ => $"{Name(source.Value)} • Выберите получателя"
            };
        }

        public static string Name(RelayEndpoint endpoint) => endpoint.Kind switch
        {
            RelayEndpointKind.Bore => $"Скважина {endpoint.Index + 1}",
            RelayEndpointKind.Robot => $"Робот {endpoint.Index + 1}",
            _ => "Приёмник"
        };

        public static string IssueText(RelayIssue value) => value switch
        {
            RelayIssue.Occupied => "Место занято или закрывает проход",
            RelayIssue.Unplaced => "Поставьте робота на свободное место",
            RelayIssue.TooFar => "Получатель вне радиуса",
            RelayIssue.InvalidSource => "Выберите скважину или робота",
            RelayIssue.InvalidTarget => "Недопустимый получатель",
            RelayIssue.BlockedPlacement => "Место за краем или на проходе",
            RelayIssue.Limit => "Достигнут предел установок",
            RelayIssue.Cycle => "Маршрут замкнётся в цикл",
            RelayIssue.Disconnected => "Нет пути к приёмнику",
            _ => "Точка вне рабочей площадки"
        };

        public static RelayPosition Position(Vector3 world) => new(world.x, world.z);
        public static Vector3 World(RelayPosition point) => new(point.X, 0, point.Z);
    }
}
