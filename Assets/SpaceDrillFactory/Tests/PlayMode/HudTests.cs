using System.Collections;
using NUnit.Framework;
using SpaceDrill.Core;
using SpaceDrill.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SpaceDrill.Tests
{
    public sealed class HudTests
    {
        [UnityTest]
        public IEnumerator JoystickLightsUpOnlyForItsOwnerAndDimsOnReleaseOrFocusLoss()
        {
            yield return SceneManager.LoadSceneAsync("Graybox", LoadSceneMode.Single);
            yield return null;
            var camp = GameObject.Find("Camp");
            var movement = camp.GetComponent<GrayboxMovement>();
            var group = camp.transform.Find("Expedition/Joystick").GetComponent<CanvasGroup>();
            var stick = movement.Stick;
            float idle = group.alpha;
            Assert.That(idle, Is.InRange(.01f, .1f));
            Assert.That(group.blocksRaycasts, Is.False);

            // Keep hardware polling from cancelling the synthetic touch.
            movement.enabled = false;
            stick.Begin(2, stick.Center);
            yield return null;
            Assert.That(group.alpha, Is.EqualTo(1f));
            stick.Drag(2, stick.Center + Vector2.up * stick.Radius);
            stick.End(3);
            yield return null;
            Assert.That(group.alpha, Is.EqualTo(1f));
            stick.End(2);
            yield return null;
            Assert.That(group.alpha, Is.EqualTo(idle));
            stick.Begin(4, stick.Center);
            yield return null;
            Assert.That(group.alpha, Is.EqualTo(1f));
            movement.enabled = true;
            camp.SendMessage("OnApplicationFocus", false);
            yield return null;
            Assert.That(group.alpha, Is.EqualTo(idle));
        }

        [UnityTest]
        public IEnumerator NoDestinationShowsAutomationWithoutAPhantomArrow()
        {
            yield return SceneManager.LoadSceneAsync("Graybox", LoadSceneMode.Single);
            yield return null;
            var camp = GameObject.Find("Camp");
            var bar = camp.transform.Find("Expedition/Instruments");
            var game = camp.GetComponent<GameBootstrap>();
            var profile = Balance.Parse(game.Profile.text);
            var session = GameSession.Create(profile);
            for (int i = 0; i < BoreRing.Count - 1; i++)
            {
                var bore = session.State.Bores[i];
                var input = new TickInput(i, i, true);
                int miningTicks = Mathf.CeilToInt((float)bore.TargetDepth * profile.Hz / profile.HandRate);
                int budget = miningTicks + bore.Yield * (profile.PickupTicks + profile.SaleTicks);
                for (int j = 0; j < budget && (!bore.Complete || bore.OutputCount > 0 || session.State.BackpackCount > 0); j++)
                    session.Step(input);
            }
            for (int j = 0; j < 36; j++)
                session.Step(new TickInput(-1, -1, false, PurchaseKind.Drill, BoreRing.Count - 1));
            Assert.That(session.State.CompletedCount, Is.EqualTo(99));
            Assert.That(session.State.Bores[99].Depth, Is.Positive);
            camp.GetComponent<ExpeditionHud>().Refresh(session.State, -1, false, false, Vector3.zero, .1f, null);
            Assert.That(bar.Find("Direction").gameObject.activeSelf, Is.False);
            Assert.That(bar.Find("Action/Hint").GetComponent<Text>().text, Does.Contain("автобуры"));
        }

        [TestCase(10_000_000L, "10M")]
        [TestCase(999_999_999_999L, "999.9B")]
        [TestCase(long.MaxValue, "9.2E")]
        public void LargeWalletFitsSevenCharacters(long coins, string expected)
        {
            string value = ExpeditionHud.FormatCoins(coins);
            Assert.That(value, Is.EqualTo(expected));
            Assert.That(value.Length, Is.LessThanOrEqualTo(7));
        }

        [UnityTest]
        public IEnumerator GrayboxHudPausesWithMapAndReflectsMiningPickupAndSale()
        {
            yield return SceneManager.LoadSceneAsync("Graybox", LoadSceneMode.Single);
            yield return null;
            var camp = GameObject.Find("Camp");
            camp.SendMessage("OnApplicationFocus", true);
            var game = camp.GetComponent<GameBootstrap>();
            var movement = camp.GetComponent<GrayboxMovement>();
            var hud = camp.transform.Find("Expedition");
            var bar = hud.Find("Instruments");
            var map = bar.Find("Map").GetComponent<Button>();
            var wallet = Counter(bar, "Wallet/Value", "0");
            var cargo = Counter(bar, "Cargo/Value", "0/2");
            var layer = Counter(bar, "Layer/Value", "0/100");
            var direction = bar.Find("Direction").GetComponent<Image>();
            var depth = bar.Find("Action/Depth").GetComponent<Image>();
            var handle = hud.Find("Joystick/Handle");
            var marker = hud.Find("Marker");
            Assert.That(game.HudKit.FontLicense.text, Does.Contain("SIL OPEN FONT LICENSE"));
            Assert.That(map.IsInteractable(), Is.True);
            Assert.That(map.transition, Is.EqualTo(Selectable.Transition.SpriteSwap));
            Assert.That(map.spriteState.pressedSprite, Is.Not.Null);
            Assert.That(map.spriteState.pressedSprite, Is.Not.SameAs(map.image.sprite));
            Assert.That(direction.sprite, Is.Not.Null);
            Assert.That(direction.isActiveAndEnabled, Is.True);
            Assert.That(depth.type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(depth.sprite, Is.Not.Null);
            Assert.That(depth.gameObject.activeSelf, Is.False);
            Assert.That(handle.gameObject.activeInHierarchy, Is.True);
            Assert.That(marker.gameObject.activeInHierarchy, Is.False);

            var state = game.State;
            var bore = state.Bores[0];
            var before = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = .1f;
                movement.Move(Vector2.up, .42f);
                for (int i = 0; i < 30 && state.BackpackCount == 0; i++)
                    yield return null;
                Assert.That(game.TargetIndex, Is.Zero);
                Assert.That(state.BackpackCount, Is.EqualTo(1));
                Assert.That(cargo.text, Is.EqualTo("1/2"));
                Assert.That(direction.isActiveAndEnabled, Is.False);
                Assert.That(depth.isActiveAndEnabled, Is.True);
                float width = depth.rectTransform.rect.width;
                float trackWidth = bar.Find("Action/Track").GetComponent<Image>().rectTransform.rect.width;
                Assert.That(width / trackWidth, Is.EqualTo((float)bore.Depth / bore.TargetDepth).Within(.001f));
                long tick = state.Tick;
                int drilled = bore.Depth;
                Assert.That(drilled, Is.InRange(1, bore.TargetDepth - 1));

                var click = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                map.OnPointerClick(click);
                for (int i = 0; i < 5; i++)
                    yield return null;
                Assert.That(movement.IsOverview, Is.True);
                Assert.That(state.Tick, Is.EqualTo(tick));
                Assert.That(bore.Depth, Is.EqualTo(drilled));
                Assert.That(handle.gameObject.activeInHierarchy, Is.False);
                Assert.That(marker.gameObject.activeInHierarchy, Is.True);
                Assert.That(depth.gameObject.activeSelf, Is.False);

                map.OnPointerClick(click);
                for (int i = 0; i < 12; i++)
                    yield return null;
                Assert.That(movement.IsOverview, Is.False);
                Assert.That(handle.gameObject.activeInHierarchy, Is.True);
                Assert.That(marker.gameObject.activeInHierarchy, Is.False);
                Assert.That(state.Tick, Is.GreaterThan(tick));
                Assert.That(bore.Depth, Is.GreaterThan(drilled));
                Assert.That(depth.isActiveAndEnabled, Is.True);
                Assert.That(depth.rectTransform.rect.width, Is.GreaterThan(width));

                var player = camp.transform.Find("Scientist");
                var atBore = player.position;
                var sellPad = camp.transform.Find("SellPad");
                for (int trip = 1; trip <= 4; trip++)
                {
                    player.position = atBore;
                    for (int i = 0; i < 45 && state.BackpackCount < 2; i++)
                        yield return null;
                    bool last = trip == 4;
                    Assert.That(bore.Complete, Is.EqualTo(last));
                    Assert.That(bore.Issued, Is.EqualTo(trip * 2));
                    Assert.That(state.BackpackCount, Is.EqualTo(2));
                    Assert.That(layer.text, Is.EqualTo(last ? "1/100" : "0/100"));
                    Assert.That(cargo.text, Is.EqualTo("2/2"));
                    var hint = bar.Find("Action/Hint").GetComponent<Text>().text;
                    Assert.That(hint, Does.Contain("Рюкзак заполнен").And.Contain("К приёмнику"));
                    Assert.That(wallet.text, Is.EqualTo(((trip - 1) * 10).ToString()));
                    Assert.That(depth.gameObject.activeSelf, Is.EqualTo(!last));
                    Assert.That(direction.isActiveAndEnabled, Is.True);

                    int savedDepth = bore.Depth;
                    player.position = sellPad.position;
                    for (int i = 0; i < 30 && state.BackpackCount > 0; i++)
                        yield return null;
                    Assert.That(game.AtReceiver, Is.True);
                    Assert.That(bore.Depth, Is.EqualTo(savedDepth));
                    Assert.That(state.BackpackCount, Is.Zero);
                    Assert.That(cargo.text, Is.EqualTo("0/2"));
                    Assert.That(state.Coins, Is.EqualTo(trip * 10));
                    Assert.That(wallet.text, Is.EqualTo((trip * 10).ToString()));
                }
                Assert.That(state.Coins, Is.EqualTo(40));
                Assert.That(layer.text, Is.EqualTo("1/100"));
            }
            finally
            {
                Time.captureDeltaTime = before;
            }
        }

        static Text Counter(Transform bar, string path, string expected)
        {
            var label = bar.Find(path).GetComponent<Text>();
            Assert.That(label.isActiveAndEnabled, Is.True, path);
            Assert.That(label.font.name.Replace("-", " "), Is.EqualTo("Nunito Bold"), path);
            Assert.That(label.text, Is.EqualTo(expected), path);
            return label;
        }
    }
}
