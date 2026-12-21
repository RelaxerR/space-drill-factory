using System.Collections;
using NUnit.Framework;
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
            var cargo = Counter(bar, "Cargo/Value", "0/8");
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
                Assert.That(cargo.text, Is.EqualTo("1/8"));
                Assert.That(direction.isActiveAndEnabled, Is.False);
                Assert.That(depth.isActiveAndEnabled, Is.True);
                float width = depth.rectTransform.rect.width;
                Assert.That(width, Is.Positive);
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

                for (int i = 0; i < 200 && state.BackpackCount < 8; i++)
                    yield return null;
                Assert.That(bore.Complete, Is.True);
                Assert.That(state.BackpackCount, Is.EqualTo(8));
                Assert.That(layer.text, Is.EqualTo("1/100"));
                Assert.That(cargo.text, Is.EqualTo("8/8"));
                Assert.That(wallet.text, Is.EqualTo("0"));
                Assert.That(depth.gameObject.activeSelf, Is.False);
                Assert.That(direction.isActiveAndEnabled, Is.True);

                camp.transform.Find("Scientist").position = camp.transform.Find("SellPad").position;
                for (int i = 0; i < 30 && state.BackpackCount > 0; i++)
                    yield return null;
                Assert.That(game.AtReceiver, Is.True);
                Assert.That(state.Coins, Is.EqualTo(40));
                Assert.That(wallet.text, Is.EqualTo("40"));
                Assert.That(cargo.text, Is.EqualTo("0/8"));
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
