using System.Collections;
using System.Collections.Generic;
using TerritoryIO.Controls;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The Round scene (PRD architecture): runs one game from RoundSetup.Next, draws it, reads the touch
    /// joystick, plays the feedback, offers the revive, and when the game ends applies the results
    /// (coins, level, produce to Trading, event rewards) and shows the results screen.
    /// </summary>
    public class RoundScene : MonoBehaviour
    {
        public RoundSim Sim { get; private set; }
        private RoundRenderer view;
        private RoundHud hud;
        private Camera cam;
        private FeedbackPlayer feedback;
        private bool tracking;
        private Vector2 origin;
        private float pulse, shake;
        private Vector3 camPos; // without the shake
        private BlastEffect blast;
        private float nextDangerLook, nextDanger;
        private bool wasOutside;
        private int myArea;
        private float baseSize;
        private bool produceChanged;
        private float nextKeep;

        private void Start()
        {
            Svc.Init();
            Screen.orientation = ScreenOrientation.Portrait;
            var setup = RoundSetup.Next ?? Svc.Progress.MainSetup();
            if (setup.Profile == null) setup.Profile = Svc.Config.difficulty.ForLevel(setup.Level, Svc.AbGroup);
            Sim = new RoundSim(setup, Svc.Config);
            Sim.Metrics = new MetricsRecorder(Sim);

            cam = Camera.main;
            if (cam == null) cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = setup.Mode == RoundMode.Maze ? Theme.GrassDark : Theme.Sky;
            baseSize = Sim.Units(Svc.Config.balance.cameraSize);
            if (setup.Mode == RoundMode.Race) baseSize = Mathf.Min(baseSize, Sim.Grid.Width * 0.95f);
            cam.orthographicSize = baseSize;
            Sim.ViewHalfHeight = baseSize;
            var me = Sim.Me;
            cam.transform.position = camPos = new Vector3(me.Pos.x, me.Pos.y, -10f);

            view = new GameObject("RoundView").AddComponent<RoundRenderer>();
            view.Init(Sim);
            feedback = new FeedbackPlayer(Svc.Config.feedback, this);
            hud = new GameObject("RoundHud").AddComponent<RoundHud>();
            hud.Init(this);
            if (setup.Mode == RoundMode.Main) Toast.Drop = 350f; // messages about prizes stop under the score and the top 3

            Sim.OnCaptured += (p, gain) => { if (p.IsSubject) { feedback.Capture(gain, p.Pos); view.FillEffect(feedback.LastFill); } };
            Sim.OnKill += (k, v, gain) => { if (k.IsSubject) { feedback.Kill(gain, v.Pos); view.FillEffect(feedback.LastFill); } };
            Sim.OnCaptured += (p, gain) => LandTaken(p);
            Sim.OnDeath += (p, cause) => { if (p.IsSubject) feedback.Death(p.Pos); };
            Sim.OnLeadChanged += p => { if (p.IsSubject) feedback.Lead(p.Pos); };
            Sim.OnReviveOffered += () => hud.ShowRevive(DoRevive, () => Sim.DeclineRevive());
            Sim.OnEnded += OnEnded;
            Sim.OnNewCrop += crop => hud.NewCrop(crop);
            Sim.OnProduceChanged += (crop, n) => { hud.ProduceChanged(crop, n); produceChanged = true; };

            Sim.Prizes.CanOffer = d => d.adSeconds <= 0f || Svc.Ads.IsAvailable(PrizeAd);
            Sim.Prizes.OnGrabbed += Grabbed;
            Sim.Prizes.OnAppeared += d => feedback.PrizeAppears();
            Sim.Prizes.OnBlastStarted += (d, at) => blast = BlastEffect.Play(Sim, d, at);
            Sim.Prizes.OnBlastWave += (n, r, gain, last) => { blast.Wave(r, last); feedback.BombWave(n, last); view.FillEffect(1f); };

            if (setup.Event != null) Svc.LiveOps.GameStarted(setup.EventKey);
            if (setup.Event != null) Svc.Analytics.Log("event_started", "event", setup.Event.type, "entry_cost", setup.Event.entryFuel);
            Svc.Analytics.Log("round_started", "mode", setup.Mode, "level", setup.Level, "try", setup.Try, "profile", setup.Profile.id);
        }

        // ------------------------------------------------------------------ prizes on the map
        private const string PrizeAd = "Nitro"; // the same ad placement as in version 1

        /// <summary>The player drove over a prize. With an ad, the game waits until it ends (see Update).</summary>
        private void Grabbed(PrizeDef d)
        {
            Svc.Analytics.Log("prize_grabbed", "prize", d.id, "level", Sim.Setup.Level);
            if (d.adSeconds <= 0f) { Give(d); return; }
            Svc.Ads.ShowRewarded(PrizeAd, ok => { if (ok) Give(d); }, d.adSeconds);
        }

        private void Give(PrizeDef d)
        {
            Sim.Prizes.Give(d);
            if (d.coins > 0) Svc.Currency.Add(Currency.Coins, d.coins, "prize_" + d.id);
            feedback.Prize(Sim.Me.Pos);
            // the bomb says BOOM! on the map
            string line = d.id == PrizeDef.Ghost ? "GHOST! Nobody can cut you" : d.id == PrizeDef.Nitro ? "NITRO! Touch a rival to take all its land" : "";
            if (d.coins > 0) line += (line == "" ? "+" : "  +") + d.coins + " coins";
            if (line != "") Toast.Show(line);
        }

        private void OnDestroy() => Toast.Drop = Toast.NormalDrop;

        private void DoRevive()
        {
            bool special = Sim.Setup.Mode != RoundMode.Main; // bonus and events: a longer ad, with its own LevelPlay placement
            Svc.Ads.ShowRewarded(special ? "revive_long" : "revive", ok =>
            {
                if (ok) { Sim.Revive(); hud.HideRevive(); if (Sim.Setup.Event != null) Svc.Analytics.Log("event_revive_used", "event", Sim.Setup.Event.type); }
                else Toast.Show("The ad didn't play. Try again or tap No thanks.");
            }, special ? Svc.Config.balance.specialReviveAdSeconds : 0f);
        }

        private void Update()
        {
            if (Sim == null || SharedAdService.Showing) return; // an ad is on screen: the game waits
            Sim.HumanInput = ReadInput();
            if (InputUtil.BackPressed()) hud.TogglePause();
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Sim.Step(dt);
            hud.Tick();
            FeelTheRound();
            if (produceChanged && Time.unscaledTime >= nextKeep) KeepProduce();
        }

        /// <summary>Small sounds and vibrations while driving: leaving your land, and a beat while a rival is near your open trail.</summary>
        private void FeelTheRound()
        {
            var me = Sim.Me;
            myArea = Sim.Grid.Area(me.LandId);
            bool outside = me.Alive && me.Outside && Sim.State == RoundSim.Phase.Playing;
            if (outside && !wasOutside) feedback.LeaveLand();
            wasOutside = outside;
            var f = Svc.Config.feedback;
            if (!outside || f.dangerRadius <= 0f || me.HasGhost || Sim.Time < me.ProtectedUntil) return;
            if (Sim.Time < nextDangerLook || Sim.Time < nextDanger) return;
            nextDangerLook = Sim.Time + 0.1f;
            if (Sim.NearestRivalToTrail(me) > Sim.Units(f.dangerRadius)) return;
            nextDanger = Sim.Time + Mathf.Max(0.2f, f.dangerEverySeconds);
            feedback.Danger();
        }

        /// <summary>A rival closed a loop over some of the player's land.</summary>
        private void LandTaken(SimPlayer by)
        {
            if (by == Sim.Me || by.LandId == Sim.Me.LandId || !Sim.Me.Alive) return;
            int now = Sim.Grid.Area(Sim.Me.LandId);
            if (now < myArea) feedback.LandLost();
            myArea = now;
        }

        private void LateUpdate()
        {
            if (Sim == null) return;
            SimPlayer follow = Sim.Me;
            if (Sim.State == RoundSim.Phase.Spectating)
                foreach (var p in Sim.Players) if (p.Alive && p.Team == Sim.Me.Team) { follow = p; break; }
            Vector3 target = new Vector3(follow.Pos.x, follow.Pos.y, -10f);
            if (Sim.Setup.Mode == RoundMode.Race) target = new Vector3(Sim.Grid.Width * 0.5f, Sim.ScrollY + baseSize, -10f);
            camPos = Vector3.Lerp(camPos, target, 1f - Mathf.Exp(-8f * Time.deltaTime));
            shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 2.2f);
            float t = Time.unscaledTime * 38f, amount = Sim.Units(0.9f) * shake * shake;
            cam.transform.position = camPos + new Vector3(Mathf.Sin(t), Mathf.Sin(t * 1.3f + 1f), 0f) * amount;
            pulse = Mathf.MoveTowards(pulse, 0f, Time.deltaTime * 2.5f);
            cam.orthographicSize = baseSize * (1f - 0.06f * pulse);
        }

        public void Shake(float strength) => shake = Mathf.Max(shake, Mathf.Clamp01(strength));

        public void Pulse(float strength)
        {
            pulse = Mathf.Max(pulse, Mathf.Clamp01(strength));
            hud?.Flash(strength);
        }

        /// <summary>Floating joystick (touch anywhere and drag) or keys; same feel as version 1.</summary>
        private Vector2 ReadInput()
        {
            Vector2 keys = InputUtil.KeyboardVector();
            if (keys != Vector2.zero) return keys;
            if (!InputUtil.PointerHeld(out Vector2 pos)) { tracking = false; return Vector2.zero; }
            if (!tracking)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return Vector2.zero;
                tracking = true; origin = pos; return Vector2.zero;
            }
            float dead = Screen.dpi > 0 ? Mathf.Max(8f, Screen.dpi * 0.05f) : 10f;
            float max = Screen.dpi > 0 ? Mathf.Max(40f, Screen.dpi * 0.5f) : 80f;
            Vector2 d = pos - origin;
            if (d.magnitude > max) origin = pos - d.normalized * max;
            return d.magnitude >= dead ? d : Vector2.zero;
        }

        // ------------------------------------------------------------------ results
        private void OnEnded(GameResult r)
        {
            var mode = r.Mode;
            if (mode == RoundMode.Main || mode == RoundMode.Bonus) Svc.Progress.Apply(r);
            else Svc.LiveOps.Apply(r);
            if (Sim.Setup.Event != null && Sim.Setup.Event.type == "Tournament") Svc.Save.Data.gamesPlayed++;
            var moved = Sim.Setup.GivesProduce ? Svc.Progress.TransferProduce(r) : new List<CropAmount>();
            GameEventBus.RoundEnded(r);
            Svc.Save.SaveNow();
            if (!r.Won && Svc.Config.balance.interstitialAfterGameOver && r.EndedBy != "quit")
                Svc.Ads.ShowInterstitial("game_over", () => hud.ShowResults(r, moved));
            else hud.ShowResults(r, moved);
        }

        /// <summary>Saves this game's balances every few seconds, so closing the app in a game never loses them (PRD EL-5).</summary>
        private void KeepProduce()
        {
            if (Sim == null || Sim.State == RoundSim.Phase.Ended || !produceChanged) return;
            produceChanged = false;
            nextKeep = Time.unscaledTime + 5f;
            Svc.Progress.KeepRoundProduce(Sim);
        }

        /// <summary>From the results screen straight to the Trading page (PRD EL-2).</summary>
        public void GoToTrading()
        {
            LobbyScene.PendingPopup = "trading";
            Scenes.Load(Scenes.Lobby);
        }

        public void Continue(GameResult r)
        {
            if (r.BonusEarned && r.Mode == RoundMode.Main)
            {
                RoundSetup.Next = Svc.Progress.BonusSetup();
                Scenes.Load(Scenes.Round);
                return;
            }
            Scenes.Load(Scenes.Lobby);
        }

        /// <summary>Play again: same event (while it is on) or the next main level; costs fuel.</summary>
        public void PlayAgain(GameResult r)
        {
            ActiveEvent ev = null;
            if (Sim.Setup.Event != null)
            {
                ev = Svc.LiveOps.Active().Find(a => a.Key == Sim.Setup.EventKey && !a.Finished);
                if (ev == null) { Toast.Show("This event has ended"); Scenes.Load(Scenes.Lobby); return; }
                string why = Svc.LiveOps.Blocked(ev);
                if (why != "") { Toast.Show(why); return; }
            }
            if (!Svc.Progress.TryStartRound(ev, "play_again"))
            {
                LobbyScene.PendingPopup = "fuel";
                Scenes.Load(Scenes.Lobby);
                return;
            }
            RoundSetup.Next.Replay = true;
            Svc.Analytics.Log("play_pressed", "fuel", Svc.Currency.Get(Currency.Fuel), "source", "results");
            Scenes.Load(Scenes.Round);
        }

        public void Quit()
        {
            Sim.Quit();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused || Sim == null) return;
            KeepProduce();
            Sim.Metrics?.KeepDraft(Sim);
            Svc.Save.SaveNow();
            if (Sim.State == RoundSim.Phase.Playing && !SharedAdService.Showing) hud.Pause(true);
        }

        private void OnApplicationQuit()
        {
            KeepProduce();
            Sim?.Metrics?.KeepDraft(Sim);
            if (Svc.Ready) Svc.Save.SaveNow();
        }
    }

    /// <summary>
    /// Feedback strength (PRD 7.6): three tiers picked by event size (capture gain, kill, lead change);
    /// each tier has animation (screen pulse, particles), sound and haptics; kills and lead changes use at
    /// least the medium tier; the A/B variant multiplies every layer.
    /// </summary>
    public class FeedbackPlayer
    {
        private readonly FeedbackConfig cfg;
        private readonly RoundScene scene;
        private readonly float strength;
        /// <summary>Fill effect strength of the last feedback, for the map.</summary>
        public float LastFill { get; private set; }

        public FeedbackPlayer(FeedbackConfig cfg, RoundScene scene)
        {
            this.cfg = cfg; this.scene = scene;
            strength = cfg.For(Svc.AbGroup).strength;
        }

        private FeedbackTier TierFor(float gain)
        {
            if (gain >= Svc.Config.metrics.bigCaptureThreshold) return cfg.tiers[2]; // PRD EX-6
            return gain >= cfg.tiers[1].minGain ? cfg.tiers[1] : cfg.tiers[0];
        }

        private void Play(FeedbackTier t, Vector2 at, Sfx.Kind sound, Color color, float pitch = 1f)
        {
            LastFill = Mathf.Clamp01(t.fill * strength);
            scene.Pulse(t.pulse * strength);
            Sfx.Play(sound, t.sound * Mathf.Min(1.5f, strength), pitch);
            if (t.hapticMs > 0) TerritoryIO.Gameplay.Haptics.Vibrate(Mathf.RoundToInt(t.hapticMs * strength), Mathf.Clamp01(t.hapticStrength * strength), t.hapticMs >= 50);
            Particles.Burst(at, Mathf.RoundToInt(t.particles * strength), color, scene.Sim.Res);
        }

        private int combo;
        private float lastCapture = -99f;

        /// <summary>Captures soon after each other sound a note higher every time.</summary>
        public void Capture(float gain, Vector2 at)
        {
            combo = Time.time - lastCapture <= cfg.comboSeconds ? Mathf.Min(combo + 1, Scale.Length - 1) : 0;
            lastCapture = Time.time;
            Play(TierFor(gain), at, Sfx.Kind.Capture, Theme.Wheat, Scale[combo]);
        }
        private static readonly float[] Scale = { 1f, 1.122f, 1.26f, 1.498f, 1.682f, 2f }; // a happy major scale
        /// <summary>At least the medium tier (PRD FB-3); a kill that brings a lot of land gets the large one.</summary>
        public void Kill(float gain, Vector2 at) => Play(TierFor(Mathf.Max(gain, cfg.tiers[1].minGain)), at, Sfx.Kind.Kill, Theme.BarnRed);
        public void Prize(Vector2 at)
        {
            Feel("prize_grabbed", Sfx.Kind.Power);
            Particles.Burst(at, Mathf.RoundToInt(cfg.tiers[1].particles * strength), Theme.Wheat, scene.Sim.Res);
        }

        /// <summary>Sound, vibration and shake of one row of the sheet "Feedback events".</summary>
        private void Feel(string id, Sfx.Kind sound, float pitch = 1f)
        {
            var e = cfg.Event(id);
            Sfx.Play(sound, e.sound * Mathf.Min(1.5f, strength), pitch);
            if (e.hapticMs > 0) TerritoryIO.Gameplay.Haptics.Vibrate(Mathf.RoundToInt(e.hapticMs * strength), Mathf.Clamp01(e.hapticStrength * strength), e.hapticMs >= 50);
            if (e.shake > 0f) scene.Shake(e.shake * strength);
        }

        public void LeaveLand() => Feel("leave_land", Sfx.Kind.Leave);
        public void Danger() => Feel("danger", Sfx.Kind.Danger);
        public void LandLost() => Feel("land_lost", Sfx.Kind.Lost);
        public void PrizeAppears() => Feel("prize_appears", Sfx.Kind.Appear);
        /// <summary>Every wave of the bomb is higher than the one before; the last one ends with a fanfare.</summary>
        public void BombWave(int number, bool last)
        {
            Feel(last ? "bomb_end" : "bomb_wave", Sfx.Kind.Boom, 0.9f + 0.15f * number);
            if (last) Sfx.Play(Sfx.Kind.Party, cfg.Event("bomb_end").sound);
            scene.Pulse((last ? 0.8f : 0.4f) * strength);
        }
        public void Lead(Vector2 at) => Play(cfg.tiers[1], at, Sfx.Kind.Claim, Theme.Wheat);
        public void Death(Vector2 at) { Feel("death", Sfx.Kind.Death); Particles.Burst(at, 20, Theme.Outline, scene.Sim.Res); }
    }

    /// <summary>Small sprites flying out of a point (capture, kill), no particle system needed.</summary>
    public class Particles : MonoBehaviour
    {
        private Vector2[] vel;
        private SpriteRenderer[] parts;
        private float life;

        public static void Burst(Vector2 at, int n, Color color, int res)
        {
            if (n <= 0) return;
            var go = new GameObject("Burst");
            go.transform.position = at;
            var b = go.AddComponent<Particles>();
            b.parts = new SpriteRenderer[n];
            b.vel = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                var sr = new GameObject("p").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(go.transform, false);
                sr.sprite = Icons.Get(i % 3 == 0 ? "star" : "circle", color);
                sr.sortingOrder = 50;
                sr.transform.localScale = Vector3.one * res * Random.Range(0.4f, 0.9f) / 0.96f;
                float a = Random.value * Mathf.PI * 2f;
                b.vel[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(6f, 14f) * res;
                b.parts[i] = sr;
            }
        }

        private void Update()
        {
            life += Time.deltaTime;
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].transform.localPosition += (Vector3)(vel[i] * Time.deltaTime);
                vel[i] *= 1f - 3f * Time.deltaTime;
                var c = parts[i].color; c.a = 1f - life / 0.7f; parts[i].color = c;
            }
            if (life > 0.7f) Destroy(gameObject);
        }
    }
}
