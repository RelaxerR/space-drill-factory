using UnityEngine;

namespace SpaceDrillFactory.Editor
{
    public sealed partial class GrayboxBuilder
    {
        void Models()
        {
            Prefab("IceCylinder", p => Surface(p, 0, Radius, "Frost", true));
            Prefab("Shore", p => Surface(p, Radius, 37.5f, "Rim", true));
            Prefab("Ocean", p => Surface(p, 0, Radius, "Sea", false));
            Prefab("Scientist", Scientist);
            Prefab("HandDrill", HandDrill);
            Prefab("AutoDrill", AutoDrill);
            Prefab("Penguin", p => Penguin(p, false, false));
            Prefab("RobotPenguin", p => Penguin(p, true, false));
            Prefab("FilterPenguin", p => Penguin(p, true, true));
            Prefab("Rocket", Rocket);
            Prefab("BorePoint", p =>
            {
                Drum(p, "Collar", "Snow", .017f, 1.36f, .034f);
                Drum(p, "Mouth", "Steel", .036f, 1.09f, .02f);
                Drum(p, "Core", "Rim", .05f, .84f, .012f);
                Sockets(p);
            });
            Prefab("Deposit", p =>
            {
                Drum(p, "Source", "Aqua", .05f, 1.45f, .1f);
                for (int i = 0; i < 5; i++)
                {
                    var tooth = Box(p, "Crystal" + i, "Snow", 0, .18f, .6f, .24f, .36f, .24f);
                    tooth.RotateAround(p.position, Vector3.up, i * 72);
                }
                Sockets(p);
            });
            Prefab("RelaySlot", p =>
            {
                Drum(p, "Base", "Steel", .025f, 1.42f, .05f);
                Drum(p, "Socket", "Snow", .05f, 1.23f, .04f);
                Chevron(p, "Axis", "Steel", .082f, .09f);
                Node(p, "RobotSocket", 0, .07f);
                BoundsBox(p, 1.4f, .5f, 1.4f, true);
            });
            Prefab("IceCube", p =>
            {
                Box(p, "Cube", "Aqua", 0, .17f, 0, .34f, .34f, .34f);
                Box(p, "Glint", "Snow", -.09f, .34f, .08f, .08f, .012f, .11f);
                BoundsBox(p, .34f, .34f, .34f, true);
            });
            Prefab("Mineral", p =>
            {
                Box(p, "Gem", "Purple", 0, .22f, 0, .25f, .25f, .25f).Rotate(45, 0, 35);
                BoundsBox(p, .4f, .44f, .4f, true);
            });
            Prefab("BioSample", p =>
            {
                Drum(p, "Base", "Navy", .04f, .28f, .08f);
                Drum(p, "Vial", "Mint", .23f, .25f, .3f);
                Drum(p, "Seal", "Snow", .41f, .28f, .06f);
                BoundsBox(p, .28f, .44f, .28f, true);
            });
            Prefab("Coin", p =>
            {
                Drum(p, "Coin", "Gold", .045f, .38f, .09f);
                Drum(p, "Stamp", "Orange", .095f, .26f, .014f);
            });
            Prefab("Purifier", p =>
            {
                Box(p, "Base", "Navy", 0, .25f, 0, 1.46f, .5f, 1.6f);
                Drum(p, "Chamber", "Mint", .87f, 1.05f, .8f);
                Drum(p, "Cap", "Snow", 1.29f, 1.18f, .2f);
                Drum(p, "Gauge", "Sea", 1.4f, .68f, .06f);
                Box(p, "Intake", "Aqua", 0, .57f, -.72f, .8f, .14f, .46f);
                Box(p, "Discharge", "Purple", 0, .57f, .72f, .8f, .14f, .46f);
                Node(p, "Input", 0, .64f, -.76f);
                Node(p, "Output", 0, .64f, .76f);
                BoundsBox(p, 1.46f, 1.4f, 1.6f);
            });
            Prefab("Warehouse", p => Bin(p, false));
            Prefab("Receiver", p => Bin(p, true));
            Prefab("BuyPad", p => Pad(p, "Sea"));
            Prefab("SellPad", p => Pad(p, "Gold"));
            Prefab("UpgradePad", p => Pad(p, "Purple"));
        }

        static void Sockets(Transform p)
        {
            Node(p, "DrillSocket", 0, .06f);
            Node(p, "Output", 0, .07f, .78f);
            BoundsBox(p, 1.5f, .55f, 1.5f, true);
        }

        void Scientist(Transform p)
        {
            var body = p.gameObject.AddComponent<CapsuleCollider>();
            body.radius = .39f;
            body.height = 1.82f;
            body.center = Vector3.up * .91f;
            var rb = p.gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            Ball(p, "Suit", "Orange", 0, .77f, 0, .74f, .9f, .6f);
            Box(p, "Pack", "Steel", 0, .84f, -.39f, .58f, .71f, .38f);
            Box(p, "Tray", "Orange", 0, 1.2f, -.48f, .59f, .1f, .5f);
            Ball(p, "Helmet", "Snow", 0, 1.41f, 0, .9f, .86f, .88f);
            Ball(p, "Visor", "Visor", 0, 1.45f, .22f, .81f, .6f, .61f);
            Ball(p, "Reflection", "Aqua", .16f, 1.6f, .446f, .19f, .08f, .06f);
            foreach (int side in new[] { -1, 1 })
            {
                Box(p, "Boot" + side, "Navy", side * .2f, .14f, .055f, .32f, .28f, .49f);
                Box(p, "Leg" + side, "Orange", side * .2f, .4f, 0, .29f, .32f, .32f);
                Ball(p, "Sleeve" + side, "Orange", side * .36f, .92f, .19f, .31f, .38f, .64f);
                Ball(p, "Glove" + side, "Navy", side * .29f, 1, .51f, .24f, .27f, .28f);
            }
            Node(p, "ToolSocket", 0, .06f, .64f);
            Node(p, "BackpackSocket", 0, 1.25f, -.51f);
        }

        void Auger(Transform p, float width)
        {
            var axis = Node(p, "Auger");
            Drum(axis, "Shaft", "Steel", .45f, width * .38f, .9f);
            for (int i = 0; i < 8; i++)
                Box(axis, "Flight" + i, "Orange", 0, .08f + .09f * i, 0, width, .07f, width * .35f)
                    .localRotation = Quaternion.Euler(0, 45 * i, 16);
        }

        void HandDrill(Transform p)
        {
            Auger(p, .28f);
            Box(p, "Crank", "Steel", 0, .94f, 0, .77f, .1f, .1f);
            Box(p, "Grip", "Orange", .3f, 1.06f, 0, .12f, .29f, .12f);
            Node(p, "Tip");
        }

        void AutoDrill(Transform p)
        {
            Auger(p, .54f);
            foreach (int side in new[] { -1, 1 })
            {
                Box(p, "Foot" + side, "Navy", side * .57f, .085f, 0, .38f, .17f, 1.06f);
                Box(p, "Strut" + side, "Steel", side * .55f, .66f, 0, .18f, 1.12f, .27f);
            }
            Drum(p, "Chassis", "Navy", .98f, 1.35f, .25f);
            Drum(p, "Motor", "Orange", 1.34f, 1.19f, .5f);
            Drum(p, "Housing", "Steel", 1.62f, .82f, .12f);
            Drum(p, "Lamp", "Mint", 1.72f, .4f, .1f);
            Node(p, "Output", 0, .01f, .78f);
            BoundsBox(p, 1.52f, 1.73f, 1.06f);
        }

        void Penguin(Transform p, bool robot, bool filter)
        {
            string shell = robot ? "Navy" : "Visor";
            Ball(p, "Body", shell, 0, .54f, 0, .75f, .93f, .66f);
            Ball(p, "Belly", "Snow", 0, .52f, .14f, .61f, .78f, .48f);
            Ball(p, "Head", shell, 0, 1, .04f, .74f, .69f, .68f);
            Box(p, "Beak", "Orange", 0, .95f, .39f, .21f, .11f, .24f);
            foreach (int side in new[] { -1, 1 })
            {
                Ball(p, "Foot" + side, "Orange", side * .16f, .08f, .13f, .27f, .16f, .46f);
                Ball(p, "Eye" + side, robot ? "Aqua" : "Snow", side * .15f, 1.12f, .329f,
                    .1f, robot ? .16f : .1f, .09f);
                if (robot)
                    Box(p, "Flipper" + side, "Steel", side * .34f, .55f, .31f, .24f, .17f, .72f);
                else
                    Ball(p, "Wing" + side, shell, side * .36f, .56f, 0, .16f, .63f, .26f).Rotate(0, 0, side * 16);
            }
            if (!robot) return;
            Node(p, "CargoSocket", 0, .5f, .57f);
            BoundsBox(p, .8f, 1.34f, .72f);
            if (filter)
            {
                Box(p, "Scanner", "Purple", 0, 1.38f, .04f, .94f, .25f, .34f);
                Box(p, "IndicatorA", "Mint", -.32f, 1.51f, .04f, .21f, .07f, .27f);
                Box(p, "IndicatorB", "Gold", .32f, 1.51f, .04f, .21f, .07f, .27f);
                Node(p, "OutputA", -.58f, .5f, 0);
                Node(p, "OutputB", 0, .5f, .8f);
            }
            else Node(p, "Output", 0, .5f, .8f);
        }

        void Bin(Transform p, bool receiver)
        {
            Box(p, "Bin", "Navy", 0, .35f, 0, 1.55f, .7f, 1.21f);
            string rim = receiver ? "Orange" : "Steel";
            foreach (int side in new[] { -1, 1 })
            {
                Box(p, "Edge" + side, rim, side * .7f, .8f, 0, .16f, .34f, 1.23f);
                Box(p, "Lip" + side, rim, 0, .8f, side * .54f, 1.25f, .33f, .15f);
            }
            if (receiver)
                Box(p, "Ready", "Mint", 0, .97f, .54f, .54f, .08f, .16f);
            else
                Box(p, "Divider", rim, .27f, .8f, 0, .08f, .34f, 1);
            Node(p, receiver ? "Input" : "CargoSocket", 0, .7f);
            BoundsBox(p, 1.55f, .98f, 1.22f);
        }

        void Chevron(Transform p, string key, string color, float y, float z)
        {
            foreach (int side in new[] { -1, 1 })
                Box(p, key + side, color, side * .165f, y, z, .46f, .035f, .135f).Rotate(0, side * 37, 0);
        }

        void Pad(Transform p, string color)
        {
            Box(p, "Border", "Snow", 0, .022f, 0, 1.62f, .044f, 1.62f);
            Box(p, "Surface", color, 0, .05f, 0, 1.44f, .036f, 1.44f);
            Node(p, "LabelSocket", 0, .1f, .58f);
            BoundsBox(p, 1.62f, .4f, 1.62f, true);
            var symbol = Node(p, "Symbol");
            if (color == "Gold")
            {
                Drum(symbol, "Coin", "Orange", .075f, .88f, .03f);
                Drum(symbol, "Face", "Gold", .1f, .65f, .03f);
            }
            else if (color == "Purple")
            {
                Chevron(symbol, "Lower", "Snow", .08f, -.2f);
                Chevron(symbol, "Upper", "Snow", .08f, .19f);
            }
            else
            {
                Box(symbol, "PlusX", "Snow", 0, .08f, 0, .9f, .04f, .22f);
                Box(symbol, "PlusZ", "Snow", 0, .085f, 0, .22f, .04f, .9f);
            }
        }

        void Rocket(Transform p)
        {
            Drum(p, "Nozzle", "Navy", .42f, 1.32f, .64f);
            Drum(p, "Hull", "Snow", 2.1f, 2, 3);
            Drum(p, "Stripe", "Orange", 3.42f, 2.07f, .34f);
            Ball(p, "Nose", "Orange", 0, 3.65f, 0, 2, 2.74f, 2);
            Ball(p, "Window", "Visor", 0, 2.74f, .94f, .95f, .95f, .26f);
            Box(p, "Door", "Steel", 0, 1.39f, .96f, .94f, 1.58f, .14f);
            Node(p, "Hatch", 0, .6f, 1.04f);
            Box(p, "Ramp", "Steel", 0, .3f, 1.91f, .94f, .08f, 1.9f).Rotate(18, 0, 0);
            foreach (int side in new[] { -1, 1 })
                Box(p, "Fin" + side, "Orange", side * 1.1f, .91f, 0, .54f, 1.8f, 1.25f);
            BoundsBox(p, 2.1f, 4.7f, 2);
        }
    }
}
