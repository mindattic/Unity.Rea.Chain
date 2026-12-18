using MindAttic.Chain.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MindAttic.Chain
{
    /// <summary>
    /// U.CHN-T194: <c>--tour</c> on the command line plays the game by itself, for filming. Once Main has loaded it
    /// gets a <see cref="TourDirector"/>, which drives the seat through <see cref="SeatInput.Autopilot"/>, the same
    /// path a player's input takes. A normal launch is unaffected.
    /// </summary>
    public static class TourMode
    {
        public const string Flag = "--tour";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (!DemoBootstrap.HasCommandLineFlag(Flag))
            {
                return;
            }

            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "Main" && Object.FindAnyObjectByType<TourDirector>() == null)
            {
                new GameObject("TourDirector").AddComponent<TourDirector>();
            }
        }
    }

    /// <summary>
    /// The tour's player: orbits the nearest enemy so the mace whips through it, grabs and throws with the grapple
    /// every <see cref="GrappleEvery"/> seconds, flies to a heart once HP is low, presses <c>]</c>, M, U, Pause and
    /// <c>[</c> on cue, and presses R at <see cref="LoopSeconds"/> to start the loop over. Any real input hands the
    /// seat back and ends the tour. The hit box overlay and the frame rate stay hidden while it plays. Nothing is saved.
    /// </summary>
    public sealed class TourDirector : MonoBehaviour
    {
        public float LoopSeconds = 180f;
        public float GrappleEvery = 18f;
        public float GrappleHold = 1.2f;
        public float HeartBelowHp = 0.7f;
        public float FlySpeed = 9f;
        public float OrbitSpeed = 3f;

        private GameSession _session;
        private AngelController _angel;
        private SeatInput _seat;
        private GameHud _hud;
        private bool _hidZones;
        private bool _hidFps;
        private float _time;
        private float _orbitAngle;

        private void Update()
        {
            if (_seat != null)
            {
                HideOverlays();
                return;
            }

            _session = FindAnyObjectByType<GameSession>();
            _angel = _session != null ? _session.Angel : null;
            _seat = _angel != null && _angel.Session != null ? _angel.GetComponent<SeatInput>() : null;
            if (_seat == null)
            {
                return;
            }

            _hud = FindAnyObjectByType<GameHud>();
            _seat.Autopilot = Next;
            _seat.AutopilotEnded += OnHandedBack;
        }

        private void HideOverlays()
        {
            if (_hud == null)
            {
                return;
            }

            if (_hud.Options.Zones)
            {
                _hud.ToggleZones();
                _hidZones = true;
            }

            if (_hud.ShowFps)
            {
                _hud.ShowFps = false;
                _hidFps = true;
            }
        }

        private void OnHandedBack() => Destroy(gameObject);

        private void OnDestroy()
        {
            if (_hud != null)
            {
                if (_hidZones && !_hud.Options.Zones)
                {
                    _hud.ToggleZones();
                }

                if (_hidFps)
                {
                    _hud.ShowFps = true;
                }
            }

            if (_seat == null)
            {
                return;
            }

            _seat.AutopilotEnded -= OnHandedBack;
            if (_seat.Autopilot == (System.Func<float, SeatInput.Frame>)Next)
            {
                _seat.Autopilot = null;
            }
        }

        private SeatInput.Frame Next(float deltaTime)
        {
            var before = _time;
            _time += deltaTime;
            var frame = new SeatInput.Frame();

            if (Cue(before, LoopSeconds))
            {
                frame.Reset = true;
                _time = 0f;
                return frame;
            }

            frame.ChainLonger = Cue(before, 40f) || Cue(before, 42f);
            frame.ToggleMaceMode = Cue(before, 60f) || Cue(before, 100f);
            frame.SkinLinks = Cue(before, 80f);
            frame.Pause = Cue(before, 120f) || Cue(before, 123f);
            frame.ChainShorter = Cue(before, 140f) || Cue(before, 142f);

            var state = _session.State;
            if (state.IsPaused)
            {
                return frame;
            }

            var sinceGrapple = (_time - 12f) % GrappleEvery;
            frame.GrappleHeld = _time >= 12f && sinceGrapple < GrappleHold;
            frame.MouseDelta = Steer(Target(state, deltaTime), deltaTime);
            return frame;
        }

        private bool Cue(float before, float at) => before < at && _time >= at;

        private Vector2 Target(GameState state, float deltaTime)
        {
            var world = _session.World;
            if (state.Hp < state.MaxHp * HeartBelowHp)
            {
                foreach (var heart in world.Hearts)
                {
                    if (!heart.PickedUp)
                    {
                        return PlaythroughActions.HeartTeleportTarget(heart).ToUnity();
                    }
                }
            }

            var hand = _angel.HandSocket;
            var center = Vector2.zero;
            var nearest = float.MaxValue;
            foreach (var enemy in world.Enemies)
            {
                if (!enemy.IsAlive || !enemy.InWorld)
                {
                    continue;
                }

                var position = enemy.Position.ToUnity();
                var distance = (position - hand).sqrMagnitude;
                if (distance < nearest)
                {
                    nearest = distance;
                    center = position;
                }
            }

            var chain = _angel.Chain;
            var mace = chain != null ? chain.GetComponent<MaceController>() : null;
            var reach = mace != null ? (chain.GetLinkPosition(mace.MaceIndex) - hand).magnitude : 2f;
            _orbitAngle += OrbitSpeed * deltaTime;
            var radius = Mathf.Clamp(reach * 0.6f, 0.8f, 3f);
            return center + new Vector2(Mathf.Cos(_orbitAngle), Mathf.Sin(_orbitAngle)) * radius;
        }

        /// <summary>The mouse delta that moves the angel toward <paramref name="target"/> at <see cref="FlySpeed"/>.</summary>
        private Vector2 Steer(Vector2 target, float deltaTime)
        {
            var flight = _angel.Flight;
            if (flight == null || flight.Config.Sensitivity <= 0f)
            {
                return Vector2.zero;
            }

            var move = Vector2.ClampMagnitude(target - flight.Position.ToUnity(), FlySpeed * deltaTime);
            return move / flight.Config.Sensitivity;
        }
    }
}
