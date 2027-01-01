using System.Collections;
using System.Linq;
using NUnit.Framework;
using SpaceDrill.Core;
using SpaceDrill.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpaceDrill.Tests
{
    public sealed class IceBurstTests
    {
        [UnityTest]
        public IEnumerator IceBurstsMatchTransactionsAndClearOnMapAndTimeout()
        {
            yield return SceneManager.LoadSceneAsync("Graybox", LoadSceneMode.Single);
            yield return null;
            var camp = GameObject.Find("Camp");
            var game = camp.GetComponent<GameBootstrap>();
            var player = camp.transform.Find("Scientist");
            var movement = camp.GetComponent<GrayboxMovement>();
            var pool = camp.transform.Find("IceBursts");
            var sprites = pool.GetComponentsInChildren<SpriteRenderer>();
            Assert.That(sprites, Has.Length.EqualTo(8));
            Assert.That(sprites.Any(s => s.enabled), Is.False);
            var before = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = .05f;
                camp.SendMessage("OnApplicationFocus", true);
                var bore = GameObject.Find("Bore_000").transform;
                player.position = bore.position;
                for (int i = 0; i < 5 && game.State.Bores[0].Depth == 0; i++) yield return null;
                Assert.That(sprites.Any(s => s.enabled && s.sprite == game.IceChips &&
                    Vector3.Distance(s.transform.position, bore.position) < .45f), Is.True);
                player.position = bore.position - Vector3.forward * 3;
                for (int i = 0; i < 9; i++) yield return null;
                Assert.That(sprites.Any(s => s.enabled), Is.False, "Contact chips must stop when leaving the bore.");
                player.position = bore.position;
                for (int i = 0; i < 50 && game.State.Bores[0].Issued == 0; i++) yield return null;
                var output = bore.Find("Output").position;
                var chips = sprites.Single(s => s.enabled && Vector3.Distance(s.transform.position, output) < .6f);
                Assert.That(chips.sprite, Is.SameAs(game.IceChips));
                for (int i = 0; i < 10 && game.State.BackpackCount == 0; i++) yield return null;
                var pickup = sprites.Single(s => s.enabled && s.sprite == game.Sparkle);
                Assert.That(Vector3.Distance(pickup.transform.position, player.Find("BackpackSocket").position),
                    Is.LessThan(1));
                movement.IsOverview = true;
                yield return null;
                Assert.That(sprites.Any(s => s.enabled), Is.False);
                movement.IsOverview = false;
                Assert.That(game.State.BackpackCount, Is.EqualTo(1));
                long beforeSale = game.State.Coins;
                int price = Balance.Parse(game.Profile.text).IcePrice;
                player.position = camp.transform.Find("SellPad").position;
                for (int i = 0; i < 16 && game.State.Coins == beforeSale; i++) yield return null;
                var sale = sprites.Single(s => s.enabled);
                Assert.That(sale.sprite, Is.SameAs(game.Sparkle));
                Assert.That(Vector3.Distance(sale.transform.position, camp.transform.Find("Receiver/Input").position),
                    Is.LessThan(1));
                for (int i = 0; i < 9; i++) yield return null;
                Assert.That(sprites.Any(s => s.enabled), Is.False);
                Assert.That(pool.childCount, Is.EqualTo(sprites.Length));
                Assert.That(game.State.BackpackCount, Is.Zero);
                Assert.That(game.State.Coins, Is.EqualTo(beforeSale + price));
            }
            finally
            {
                movement.IsOverview = false;
                Time.captureDeltaTime = before;
            }
        }
    }
}
