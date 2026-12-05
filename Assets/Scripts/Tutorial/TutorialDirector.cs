using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Nailers.Levels;

namespace Nailers.Tutorial
{
    // The tutorial (TutorialLevel.unity): a room level (RoomLevelDirector does rooms, gates, enemies, coins,
    // shop, respawns, camera, HUD) that walks the player through the game one step at a time. Each prompt
    // waits until the player has done it:
    //   training room:  move -> aim -> shoot -> dash -> the door to the next room opens
    //   fight room:     a worker (red circle = it's about to swing), then a drone appears (red line = its shot)
    //   back to shop:   pick up the coins -> open the shop with E -> buy an upgrade
    //   exit:           the far door opens; E there loads Level 1
    // Nothing carries over: coins and upgrades belong to this scene only.
    // Put this on the "Game director" object (Nailers > Set Up Tutorial does it for you).
    public sealed class TutorialDirector : RoomLevelDirector
    {
        [Header("After the tutorial")]
        public string nextSceneName = "Level1";
        [Tooltip("Used in the editor when the next scene isn't in the build list yet.")]
        public string nextScenePath = "Assets/Scenes/Level1.unity";
        public float nextSceneDelay = 3f;

        [Header("What each step asks for")]
        public float moveDistance = 3f;
        public float aimDegrees = 180f;
        public int shotsNeeded = 3;

        enum Step { Move, Aim, Shoot, Dash, NextRoom, Worker, Drone, Coins, OpenShop, Buy, Exit }
        static readonly string[,] Prompts =
        {
            {"Move", "Walk around with W A S D (or the arrow keys)."},
            {"Aim", "Move the mouse: the Kid turns to face the cursor."},
            {"Shoot", "Click the left mouse button (or press F) to fire nails."},
            {"Dash", "Press Space (or right-click) to dash. Nothing can hit you mid-dash."},
            {"Next room", "The door is open. Go through it: enemies are waiting."},
            {"Workers", "A red circle means it's about to swing: step out of it, then shoot back."},
            {"Drones", "A red line shows where its shot will go: step aside or dash, then shoot back."},
            {"Coins", "Enemies drop coins. Walk over them to pick them up."},
            {"The shop", "Go back to the shop counter and press E."},
            {"Buy an upgrade", "Pick something you can afford, like Nail damage (+1 damage)."},
            {"Exit", "The far door is open. Walk up to it and press E to start Level 1."},
        };
        static readonly Color PromptGold = new Color(1, .76f, .34f);
        static readonly Color DoneGreen = new Color(.45f, .9f, .55f);

        Step step;
        Room trainingRoom, fightRoom;
        Gate trainingDoor, exitGate;
        LevelEnemy worker, drone;
        Vector3 lastPosition, lastAim;
        float moved, turned, nextCoinCheck, stepDoneAt = -99;
        int shots, lastMoney;
        bool bought;
        string lastDone;

        // ---------------------------------------------------------------- level settings (no boss here)

        protected override string LevelLabel => "Tutorial";
        protected override string SetupMenuName => "Nailers > Set Up Tutorial";
        protected override string ClearedTitle => "TUTORIAL COMPLETE";
        protected override string BossDefeatedTitle => "";
        protected override string BossName => "";
        protected override float BossMaxHealth => 1;
        protected override bool HasBossFight => false;
        protected override GameObject FindDefaultBoss() => null;
        protected override bool IsBossObjectName(string name) => false;
        // The tutorial's coins and upgrades stay here: a playthrough starts fresh in Level 1.
        protected override bool CarriesRunProgress => false;

        // ---------------------------------------------------------------- set up

        protected override void OnLevelReady()
        {
            trainingRoom = CurrentRoom;
            foreach (var room in Rooms)
                if (room != trainingRoom && room.Enemies.Count > 0) { fightRoom = room; break; }
            if (fightRoom != null)
                foreach (var e in fightRoom.Enemies)
                {
                    if (e.Type == LevelEnemy.Kind.Drone) { if (drone == null) drone = e; }
                    else if (worker == null) worker = e;
                }
            // One enemy at a time: the drone waits until the worker is down.
            if (worker != null && drone != null) drone.gameObject.SetActive(false);

            foreach (var g in Gates)
            {
                if (g.Other == null && g.Owner == fightRoom) exitGate = g;
                else if ((g.Owner == trainingRoom && g.Other == fightRoom) || (g.Owner == fightRoom && g.Other == trainingRoom)) trainingDoor = g;
            }
            if (fightRoom == null) Debug.LogWarning("Tutorial: no room with enemies found. Run Nailers > Set Up Tutorial.");

            RunProgress.Clear();
            lastPosition = PlayerTransform.position;
            lastAim = Player.AimDirection;
            lastMoney = Stats.TotalMoney;
            SetStep(Step.Move);
        }

        // The door to the fight room stays shut until the basics are done; the exit until the shop's done.
        protected override bool GateMayOpen(Gate gate)
        {
            if (gate == trainingDoor) return step >= Step.NextRoom;
            if (gate == exitGate) return step >= Step.Exit;
            return true;
        }

        protected override bool ExitAllowed => step >= Step.Exit;

        void SetStep(Step next)
        {
            if (next > step) { lastDone = Prompts[(int)step, 0]; stepDoneAt = Time.time; } // forward only
            step = next;
            RefreshGates();
        }

        // ---------------------------------------------------------------- watching the player

        protected override void OnLevelUpdate()
        {
            if (Finished || Player == null) return;

            // Anything bought at any point counts (even before the shop step).
            if (ShopOpen && Stats.TotalMoney < lastMoney) bought = true;
            lastMoney = Stats.TotalMoney;

            switch (step)
            {
                case Step.OpenShop:
                    if (bought) SetStep(Step.Exit);
                    else if (ShopOpen) SetStep(Step.Buy);
                    return;
                case Step.Buy:
                    if (bought) SetStep(Step.Exit);
                    else if (!ShopOpen) SetStep(Step.OpenShop);
                    return;
            }
            if (!Live) return;

            Vector3 position = PlayerTransform.position;
            Vector3 aim = Player.AimDirection;
            switch (step)
            {
                case Step.Move:
                    moved += Flat(position - lastPosition).magnitude;
                    if (moved >= moveDistance) SetStep(Step.Aim);
                    break;
                case Step.Aim:
                    turned += Vector3.Angle(lastAim, aim);
                    if (turned >= aimDegrees) SetStep(Step.Shoot);
                    break;
                case Step.Shoot:
                    if (shots >= shotsNeeded) SetStep(Step.Dash);
                    break;
                case Step.Dash:
                    if (Player.IsDashing) SetStep(fightRoom != null ? Step.NextRoom : Step.Coins);
                    break;
                case Step.NextRoom:
                    if (ActiveRoom == fightRoom) SetStep(worker != null ? Step.Worker : Step.Drone);
                    break;
                case Step.Coins:
                    if (Time.time >= nextCoinCheck)
                    {
                        nextCoinCheck = Time.time + .25f;
                        if (FindObjectsByType<LevelCoin>().Length == 0) SetStep(bought ? Step.Exit : Step.OpenShop);
                    }
                    break;
            }
            lastPosition = position;
            lastAim = aim;
        }

        protected override void OnPlayerFired()
        {
            if (step == Step.Shoot) shots++;
        }

        protected override void OnEnemyDefeated(LevelEnemy enemy)
        {
            if (enemy == worker && drone != null && !drone.Defeated)
            {
                drone.gameObject.SetActive(true);
                drone.BeginFight();
                SetStep(Step.Drone);
            }
            else if (fightRoom != null && enemy.Room == fightRoom)
            {
                foreach (var e in fightRoom.Enemies) if (!e.Defeated && e != enemy) return;
                SetStep(Step.Coins);
            }
        }

        // Died in the fight room: start that fight over, worker first.
        protected override void OnRoomReset(Room room)
        {
            if (room != fightRoom || (step != Step.Worker && step != Step.Drone)) return;
            if (worker != null && drone != null) drone.gameObject.SetActive(false);
            SetStep(worker != null ? Step.Worker : Step.Drone);
        }

        // ---------------------------------------------------------------- the end: on to Level 1

        protected override void OnFinished()
        {
            RunProgress.Clear(); // nothing from the tutorial carries into Level 1
            StartCoroutine(LoadSceneAfter(nextSceneDelay, nextSceneName, nextScenePath));
        }

        // ---------------------------------------------------------------- the prompt

        protected override void DrawLevelOverlay()
        {
            if (Finished) return;
            int index = (int)step;
            string title = Prompts[index, 0], hint = Prompts[index, 1];
            if (step == Step.Shoot) hint += $"   ({shots} / {shotsNeeded})";

            Label(new Rect(24, 22, 300, 24), $"TUTORIAL   {index + 1} / {Prompts.GetLength(0)}", small, new Color(1, 1, 1, .7f));

            var box = new Rect(450, 742, 700, 88);
            Fill(box, new Color(.05f, .07f, .09f, .62f));
            Fill(new Rect(box.x, box.y, 4, box.height), PromptGold);
            Label(new Rect(box.x + 22, box.y + 10, 660, 32), title, heading, PromptGold);
            Label(new Rect(box.x + 22, box.y + 48, 660, 26), hint, small, Color.white);

            // A short "done" tick for the step just finished.
            if (Time.time - stepDoneAt < 1.4f && lastDone != null)
                Label(new Rect(box.x, box.y - 34, box.width, 28), "Done: " + lastDone, centered, DoneGreen);
        }
    }
}
