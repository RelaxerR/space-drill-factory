using NUnit.Framework;
using SpaceDrill.Runtime;
using UnityEngine;

namespace SpaceDrill.Tests
{
    public sealed class GrayboxMovementTests
    {
        GameObject root;
        Transform player;
        Camera local;
        Camera overview;
        GrayboxMovement movement;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Movement fixture");
            player = Child("Scientist");
            CapsuleCollider capsule = player.gameObject.AddComponent<CapsuleCollider>();
            capsule.radius = .39f;
            capsule.height = 1.82f;
            capsule.center = Vector3.up * .91f;
            player.gameObject.AddComponent<Rigidbody>().isKinematic = true;
            local = CreateCamera("Local", 55, 24);
            overview = CreateCamera("Overview", 78, 100);
            movement = root.AddComponent<GrayboxMovement>();
            movement.Initialize(player, local, overview);
            root.SendMessage("OnApplicationFocus", true);
        }

        Transform Child(string name)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(root.transform, false);
            return child;
        }

        Camera CreateCamera(string name, float pitch, float distance)
        {
            Camera camera = Child(name).gameObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.aspect = .45f;
            camera.transform.rotation = Quaternion.Euler(pitch, 0, 0);
            camera.transform.position = -camera.transform.forward * distance;
            return camera;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root);

        [Test]
        public void DragOwnsOnlyOnePointerAndStartsInsideLowerSafeArea()
        {
            var stick = new GrayboxJoystick();
            stick.SetSafeArea(new Rect(10, 50, 400, 800));
            stick.Begin(1, new Vector2(200, 355));
            stick.Begin(2, new Vector2(200, 49));
            stick.Begin(3, new Vector2(11, 51));
            Assert.That(stick.Pointer, Is.EqualTo(3));
            Assert.That(stick.Center.x - stick.Radius, Is.GreaterThanOrEqualTo(10));
            Assert.That(stick.Center.y - stick.Radius, Is.GreaterThanOrEqualTo(50));
            Assert.That(stick.Axis, Is.EqualTo(Vector2.zero));

            stick.Begin(4, new Vector2(100, 100));
            stick.Drag(4, new Vector2(100, 300));
            Assert.That(stick.Axis, Is.EqualTo(Vector2.zero));
            stick.Drag(3, new Vector2(11, 600));
            stick.End(4);
            Assert.That(stick.Axis, Is.EqualTo(Vector2.up));
            stick.End(3);
            stick.Drag(3, new Vector2(11, 500));
            Assert.That(stick.Axis, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void InputIsCameraRelativeAndStopsForPauseOrFocusLoss()
        {
            local.transform.rotation = Quaternion.Euler(55, 90, 0);
            movement.Move(Vector2.up, 1);
            Assert.That(player.position.x, Is.EqualTo(4.5f).Within(.001f));
            Vector3 stopped = player.position;
            movement.Move(Vector2.zero, 1);
            root.SendMessage("OnApplicationFocus", false);
            movement.Move(Vector2.right, 1);
            root.SendMessage("OnApplicationPause", true);
            root.SendMessage("OnApplicationFocus", true);
            movement.Move(Vector2.right, 1);
            Assert.That(player.position, Is.EqualTo(stopped));
            root.SendMessage("OnApplicationPause", false);
            movement.Move(Vector2.one, 1);
            Assert.That(Vector3.Distance(stopped, player.position), Is.EqualTo(4.5f).Within(.001f));
        }

        [Test]
        public void PlayerCrossesTriggerSlidesAlongEquipmentAndCannotWalkOffShore()
        {
            BoxCollider pad = Child("Pad").gameObject.AddComponent<BoxCollider>();
            pad.isTrigger = true;
            pad.transform.position = new Vector3(1, .5f, 0);
            BoxCollider wall = Child("Station").gameObject.AddComponent<BoxCollider>();
            wall.size = new Vector3(1, 2, 10);
            wall.transform.position = new Vector3(3, 1, 0);
            Physics.SyncTransforms();

            movement.Move(Vector2.right, 2);
            Assert.That(player.position.x, Is.InRange(2.05f, 2.11f));
            movement.Move(new Vector2(1, -1), .5f);
            Assert.That(player.position.z, Is.LessThan(-1));
            Assert.That(player.position.x, Is.LessThanOrEqualTo(2.11f));
            movement.Move(Vector2.down, 20);
            Assert.That(player.position.magnitude, Is.InRange(37f, 37.11f));
            Assert.That(player.position.y, Is.Zero);
        }

        [Test]
        public void OverviewFitsRingAndReturnsToLocalViewAtEdge()
        {
            movement.Move(Vector2.right, 10);
            Vector3 start = player.position;
            movement.IsOverview = true;
            Assert.That(local.enabled, Is.False);
            Assert.That(overview.enabled, Is.True);
            movement.Move(Vector2.left, 1);
            Assert.That(player.position, Is.EqualTo(start));
            AssertInView(overview, start);
            for (int i = 0; i < 100; i++)
                AssertInView(overview, Quaternion.Euler(0, i * 3.6f, 0) * Vector3.forward * 31.8362f);

            movement.IsOverview = false;
            Assert.That(local.enabled, Is.True);
            Assert.That(overview.enabled, Is.False);
            AssertInView(local, start);
            // Turning towards the centre puts the backpack outside the player's radius.
            AssertInView(local, start + Vector3.right * .95f + Vector3.up * 2.5f);
            AssertInView(local, new Vector3(31.77f, 0, 2));
            AssertInView(local, new Vector3(31.77f, 0, -2));
        }

        static void AssertInView(Camera camera, Vector3 position)
        {
            Vector3 viewport = camera.WorldToViewportPoint(position);
            Assert.That(viewport.x, Is.InRange(0f, 1f));
            Assert.That(viewport.y, Is.InRange(0f, 1f));
            Assert.That(viewport.z, Is.GreaterThan(0));
        }
    }
}
