using System.Collections.Generic;
using TerritoryIO.View;
using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>The special games started from the lobby.</summary>
    public enum RoomKind { None, Challenge, Supernova }

    /// <summary>
    /// GameManager part: the CHALLENGE ROOM and the SUPERNOVA CHALLENGE (lobby buttons under Shop / High scores).
    ///
    /// CHALLENGE ROOM: pay challengeRoomEntryCoins (10) coins of one crop; you play that crop. Opens once you have
    /// challengeRoomUnlockStars stars. Like a level: you + challengeRoomBots (2) enemies, 3 teams, each its own crop.
    /// Crops (as big as the prizes) come and go on the map. Take a crop of YOUR kind by touching it or by taking the
    /// land under it. Most crops when the clock (challengeRoomSeconds) runs out = challengeRoomWinCoins.
    ///
    /// SUPERNOVA CHALLENGE: opens on a day you earned supernovaStarsPerDay (100) stars. Everyone for himself
    /// (you + supernovaBots). Nobody owns land: you only drive, leaving a trail of the last supernovaTrailSeconds (4 s).
    /// Touch someone's trail = he dies (and they can do it to you); you come back a moment later. Take as many crops
    /// of your kind as you can. Most crops = supernovaWinCoins.
    ///
    /// In both: every crop you take = roomCoinsPerCrop coins of that crop (and 5 in one game = a star).
    /// </summary>
    public partial class GameManager
    {
        public RoomKind Room { get; private set; }
        public bool InRoom => Room != RoomKind.None;
        /// <summary>Seconds left in the room.</summary>
        public float RoomTimeLeft { get; private set; }
        /// <summary>Your crop in the room.</summary>
        public int RoomCrop { get; private set; }

        private int[] roomCrops = new int[0];
        private int[] roomScores = new int[0];
        private readonly List<Pickup> roomPickups = new List<Pickup>();
        private float nextRoomCropTime;

        /// <summary>Crops a player took in this room.</summary>
        public int RoomScore(Player p) => p != null && p.Id - 1 < roomScores.Length ? roomScores[p.Id - 1] : 0;

        public static bool ChallengeRoomOpen(GameSettings s) => CropWallet.TotalStars >= s.challengeRoomUnlockStars;
        public static bool SupernovaOpen(GameSettings s) => CropWallet.StarsToday >= s.supernovaStarsPerDay;

        /// <summary>The values the lobby should show (back office values on top of your GameSettings file).</summary>
        public GameSettings LobbyValues => Tuned;

        // ------------------------------------------------------------------ starting from the lobby

        /// <summary>Lobby: pays the crop coins and starts the Challenge Room as that crop. False = locked or not enough coins.</summary>
        public bool StartChallengeRoom(int crop)
        {
            GameSettings s = Tuned;
            if (!ChallengeRoomOpen(s) || !Crops.HasCoins(crop) || !CropWallet.TrySpend(crop, s.challengeRoomEntryCoins)) return false;
            RoomCrop = crop;
            EnterRoom(RoomKind.Challenge);
            return true;
        }

        /// <summary>Lobby: starts the Supernova Challenge (you play corn). False = not open today.</summary>
        public bool StartSupernova()
        {
            if (!SupernovaOpen(Tuned)) return false;
            RoomCrop = Crops.Corn;
            EnterRoom(RoomKind.Supernova);
            return true;
        }

        /// <summary>A 45 s ad first (from level 4, like the other lobby ads), then the room is built.</summary>
        private void EnterRoom(RoomKind kind)
        {
            float adSeconds = Tuned.challengeAdSeconds;
            bool ad = adSeconds > 0f && Progress.Unlocked >= 3;
            if (!ad)
            {
                BuildRoom(kind);
                return;
            }
            Ads.Service.ShowRewarded(kind == RoomKind.Supernova ? "Supernova" : "ChallengeRoom", adSeconds, false,
                watched => BuildRoom(kind));
        }

        private void BuildRoom(RoomKind kind)
        {
            if (menu != null) Destroy(menu.gameObject);
            menu = null;
            InBonus = false;
            Room = kind;
            BuildWorld(true);
        }

        // ------------------------------------------------------------------ rules

        /// <summary>Room rules on the running settings (called by BuildWorld).</summary>
        private void SetUpRoomSettings()
        {
            bool nova = Room == RoomKind.Supernova;
            run.botCount = Mathf.Clamp(nova ? run.supernovaBots : run.challengeRoomBots, 1, 11);
            run.enableCrown = false;
            run.enableSword = false;
            run.enableNitro = false;
            run.enableGhost = false;
            run.enableExplosion = false;
            run.enableChallenge = false;
            run.livesPerLevel = 1;
            run.winPercent = 100f;
            run.humanColor = Crops.Colors[RoomCrop];

            // Crops: you = RoomCrop, the others the next crops that have coins (never the same as yours).
            int total = run.botCount + 1;
            roomCrops = new int[total];
            roomScores = new int[total];
            roomCrops[0] = RoomCrop;
            int next = 1;
            for (int i = 1; i < total; i++)
            {
                while (next % Crops.CoinCrops == RoomCrop) next++;
                roomCrops[i] = next % Crops.CoinCrops;
                next++;
            }
        }

        /// <summary>The room's map: Colorado (Challenge Room) or Australia (Supernova).</summary>
        private LevelInfo RoomMap => Room == RoomKind.Supernova ? Levels.Get(3) : Levels.Get(0);
        private int RoomMapSize => Mathf.Clamp(Room == RoomKind.Supernova ? run.supernovaMapSize : run.challengeRoomMapSize, 30, 250);

        private int RoomCropOf(int id) => id - 1 >= 0 && id - 1 < roomCrops.Length ? roomCrops[id - 1] : Crops.ForPlayer(id);

        /// <summary>Called by StartRound in a room: the clock and the first crops.</summary>
        private void StartRoom()
        {
            ClearRoomItems();
            System.Array.Clear(roomScores, 0, roomScores.Length);
            RoomTimeLeft = Mathf.Max(5f, Room == RoomKind.Supernova ? run.supernovaSeconds : run.challengeRoomSeconds);
            nextRoomCropTime = 0f;
            float trailAge = Room == RoomKind.Supernova ? Mathf.Max(0.5f, run.supernovaTrailSeconds) : 0f;
            foreach (Player p in players) p.TrailMaxAge = trailAge;
            string yours = Crops.Names[RoomCrop].ToUpperInvariant();
            SetNews(Room == RoomKind.Supernova
                ? $"SUPERNOVA!  Take {yours} crops.  Touch a trail = that player is out!"
                : $"CHALLENGE ROOM!  Take as many {yours} crops as you can!", 4f);
        }

        /// <summary>Every frame in a room: clock, crops coming and going, who takes them, short trails (Supernova).</summary>
        private void UpdateRoom(float dt)
        {
            if (State != GameState.Playing) return;
            RoomTimeLeft -= dt;
            if (RoomTimeLeft <= 0f)
            {
                EndRoom();
                return;
            }
            if (Room == RoomKind.Supernova) TrimTrails();

            // New crops: the kinds of the players in the room, in turn.
            if (RoundTime >= nextRoomCropTime && roomPickups.Count < run.roomMaxCrops)
            {
                SpawnRoomCrop();
                nextRoomCropTime = RoundTime + Mathf.Max(0.2f, run.roomCropInterval);
            }

            float r = run.crownPickupRadius * Res + run.roomCropSize * Res * 0.3f;
            for (int i = roomPickups.Count - 1; i >= 0; i--)
            {
                Pickup c = roomPickups[i];
                if (!c.Tick(dt))
                {
                    Destroy(c.gameObject);
                    roomPickups.RemoveAt(i);
                    continue;
                }
                var cell = new Vector2Int(Mathf.FloorToInt(c.Position.x), Mathf.FloorToInt(c.Position.y));
                int owner = Grid.GetOwner(cell.x, cell.y);
                foreach (Player p in players)
                {
                    if (!p.Alive || RoomCropOf(p.Id) != c.Crop) continue;
                    bool touched = (p.Position - c.Position).sqrMagnitude <= r * r;
                    bool occupied = Room == RoomKind.Challenge && owner == p.Id;
                    if (!touched && !occupied) continue;
                    TakeRoomCrop(p, c.Crop);
                    Destroy(c.gameObject);
                    roomPickups.RemoveAt(i);
                    break;
                }
            }
        }

        private void SpawnRoomCrop()
        {
            int crop = roomCrops[rng.Next(roomCrops.Length)];
            Vector2Int cell = FindRoomCropCell();
            var pickup = new GameObject("Crop_" + Crops.Names[crop]).AddComponent<Pickup>();
            pickup.Setup(PickupKind.Crop, SpriteFactory.CropCoin(crop), crop == RoomCrop ? SpriteFactory.Arrow : null,
                Player.CellCenter(cell), run.roomCropSize * Res, run.roomCropLifetime, Mathf.Min(3f, run.roomCropLifetime * 0.3f), crop);
            roomPickups.Add(pickup);
        }

        /// <summary>A random free spot of the map: not a trail, not hugging a wall, not on its owner's land.</summary>
        private Vector2Int FindRoomCropCell()
        {
            for (int attempt = 0; attempt < 600; attempt++)
            {
                var c = new Vector2Int(rng.Next(1, Grid.Width - 1), rng.Next(1, Grid.Height - 1));
                if (IsGoodCrownCell(c, -1)) return c;
            }
            return FindFreeCrownCell();
        }

        private void TakeRoomCrop(Player p, int crop)
        {
            roomScores[p.Id - 1]++;
            if (p != Human) return;
            VibrateOnPrize();
            SetNews($"+1 {Crops.Names[crop].ToUpperInvariant()}!   You have {roomScores[0]}", 1.5f);
            GiveCropCoins(crop, run.roomCoinsPerCrop); // GameManager.Crops.cs (5 in one game = a star)
        }

        /// <summary>Supernova: trails only keep their last supernovaTrailSeconds.</summary>
        private void TrimTrails()
        {
            float oldest = RoundTime - Mathf.Max(0.5f, run.supernovaTrailSeconds);
            foreach (Player p in players)
            {
                int n = 0;
                while (n < p.TrailTimes.Count && p.TrailTimes[n] < oldest) n++;
                if (n == 0) continue;
                for (int i = 0; i < n; i++)
                {
                    Vector2Int c = p.Trail[i];
                    if (Grid.GetTrail(c.x, c.y) != p.Id) continue;
                    // Still in the newer part of the trail (it drove over it again)? Then keep it.
                    if (p.Trail.IndexOf(c, n) >= 0) continue;
                    Grid.SetTrail(c.x, c.y, 0);
                }
                p.Trail.RemoveRange(0, n);
                p.TrailTimes.RemoveRange(0, n);
            }
        }

        /// <summary>Called by Kill(): nothing to do yet (room kills give the normal gold coins).</summary>
        private void RoomOnKill(Player victim, Player killer) { }

        /// <summary>Time's up: the most crops wins.</summary>
        private void EndRoom()
        {
            RoomTimeLeft = 0f;
            int mine = roomScores.Length > 0 ? roomScores[0] : 0;
            int best = 0;
            for (int i = 1; i < roomScores.Length; i++) best = Mathf.Max(best, roomScores[i]);
            bool won = mine > 0 && mine >= best;
            int prize = Room == RoomKind.Supernova ? run.supernovaWinCoins : run.challengeRoomWinCoins;
            if (won) AddCoins(prize);

            var lines = new List<string>();
            var order = new List<Player>(players);
            order.Sort((a, b) => RoomScore(b).CompareTo(RoomScore(a)));
            foreach (Player p in order)
                lines.Add($"<color=#{UiKit.Hex(p.Color)}>{(p == Human ? "<b>You</b>" : p.DisplayName)} ({Crops.Names[RoomCropOf(p.Id)]}): {RoomScore(p)}</color>");
            State = GameState.Victory;
            EndReason = (won ? $"You took the most crops!  +{prize} coins" : "Time's up!") + "\n<size=28>" + string.Join("   ·   ", lines) + "</size>";
            EndPercent = 0f;
            EndRank = 0;
            endTime = Time.unscaledTime;
        }

        private void ClearRoomItems()
        {
            foreach (Pickup c in roomPickups)
                if (c != null) Destroy(c.gameObject);
            roomPickups.Clear();
        }

        /// <summary>The nearest crop of the player's kind within `range` cells (bots go for it).</summary>
        public bool NearestRoomCrop(Player p, float range, out Vector2 position)
        {
            position = default;
            float best = range * range;
            bool found = false;
            int crop = RoomCropOf(p.Id);
            foreach (Pickup c in roomPickups)
            {
                if (c == null || c.Crop != crop) continue;
                float d = (c.Position - p.Position).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                position = c.Position;
                found = true;
            }
            return found;
        }
    }
}
