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
        public float HeartBelowHp = 0.85f;
        public float FlySpeed = 9f;
        public float OrbitSpeed = 5f;
        public float WhirlRadius = 0.7f;
        public float StandOffReach = 0.9f;
        public float MinStandOff = 1.5f;
        public float DodgeRadius = 1.4f;
        public float DodgeStrength = 2f;
        public float EdgeMargin = 1.5f;

        /// <summary>
        /// Seconds between hurts while the tour flies (the game's own hurt delay is 0.25 s), so a lap usually lasts the
        /// whole loop. Only the tour's session gets it, and handing the seat back restores the game's own delay.
        /// </summary>
        public float TourHurtDelay = 8f;

        private GameSession _session;
        private AngelController _angel;
        private SeatInput _seat;
        private GameHud _hud;
        private GameState _guarded;
        private float _hurtDelay;
        private bool _hidZones;
        private bool _hidFps;
        private float _time;
        private float _orbitAngle;
        private int _lap = 1;
        private int _lastHp = -1;
        private int _hurts;
        private bool _diedThisLap;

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
            Guard();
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

        /// <summary>Gives the session the tour's <see cref="TourHurtDelay"/>, handing a replaced one its own back.</summary>
        private void Guard()
        {
            var state = _session.State;
            if (state == _guarded)
            {
                return;
            }

            if (_guarded != null)
            {
                _guarded.Config.HurtDelay = _hurtDelay;
            }

            _guarded = state;
            _hurtDelay = state.Config.HurtDelay;
            state.Config.HurtDelay = Mathf.Max(_hurtDelay, TourHurtDelay);
        }

        private void OnHandedBack() => Destroy(gameObject);

        private void OnDestroy()
        {
            if (_guarded != null)
            {
                _guarded.Config.HurtDelay = _hurtDelay;
            }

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
                if (!_diedThisLap)
                {
                    Debug.Log($"[Unity.Rea.Chain] Tour lap {_lap} survived {LoopSeconds:0}s, hp {_session.State.Hp}/{_session.State.MaxHp}, hurt {_hurts} times");
                }

                frame.Reset = true;
                _time = 0f;
                _lap++;
                _hurts = 0;
                _lastHp = -1;
                _diedThisLap = false;
                return frame;
            }

            Guard();
            LogLap();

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

        private void LogLap()
        {
            var state = _session.State;
            if (_lastHp >= 0 && state.Hp < _lastHp)
            {
                _hurts++;
            }

            _lastHp = state.Hp;
            if (state.IsGameOver && !_diedThisLap)
            {
                _diedThisLap = true;
                Debug.Log($"[Unity.Rea.Chain] Tour lap {_lap} died at {_time:0.0}s, hurt {_hurts} times");
            }
        }

        private bool Cue(float before, float at) => before < at && _time >= at;

        private Vector2 Target(GameState state, float deltaTime)
        {
            var world = _session.World;
            var angel = _angel.Flight != null ? _angel.Flight.Position.ToUnity() : _angel.HandSocket;
            var arena = (world.Arena ?? GameWorld.DefaultArena).ToUnity();
            var target = angel;
            var seeking = false;
            if (state.Hp < state.MaxHp * HeartBelowHp)
            {
                foreach (var heart in world.Hearts)
                {
                    if (!heart.PickedUp)
                    {
                        target = PlaythroughActions.HeartTeleportTarget(heart).ToUnity();
                        seeking = true;
                        break;
                    }
                }
            }

            if (!seeking)
            {
                target = Whirl(world, angel, arena, deltaTime);
            }

            return Inset(arena, target + Dodge(world, angel));
        }

        /// <summary>
        /// Stands off the nearest enemy by about the chain's reach and circles a small loop there, so the mace swings
        /// round at the end of the chain and through the enemy while the angel itself stays out of reach.
        /// </summary>
        private Vector2 Whirl(GameWorld world, Vector2 angel, Rect arena, float deltaTime)
        {
            var nearest = float.MaxValue;
            Vector2? enemyAt = null;
            foreach (var enemy in world.Enemies)
            {
                if (!enemy.CanBeHit)
                {
                    continue;
                }

                var position = enemy.Position.ToUnity();
                var distance = (position - angel).sqrMagnitude;
                if (distance < nearest)
                {
                    nearest = distance;
                    enemyAt = position;
                }
            }

            var hand = _angel.HandSocket;
            var chain = _angel.Chain;
            var mace = chain != null ? chain.GetComponent<MaceController>() : null;
            var reach = mace != null ? (chain.GetLinkPosition(mace.MaceIndex) - hand).magnitude : 2f;
            _orbitAngle += OrbitSpeed * deltaTime;
            var loop = new Vector2(Mathf.Cos(_orbitAngle), Mathf.Sin(_orbitAngle)) * WhirlRadius;
            if (enemyAt == null)
            {
                return (Vector2)arena.center + loop;
            }

            var away = angel - enemyAt.Value;
            if (away.sqrMagnitude < 0.0001f)
            {
                away = (Vector2)arena.center - enemyAt.Value;
            }

            var toCenter = (Vector2)arena.center - angel;
            var edge = Mathf.Clamp01(1f - EdgeDistance(arena, angel) / EdgeMargin);
            var direction = (away.normalized + toCenter.normalized * edge * 2f).normalized;
            var standOff = Mathf.Clamp(reach * StandOffReach, MinStandOff, 4f);
            return enemyAt.Value + direction * standOff + loop;
        }

        /// <summary>A push away from every enemy closer than <see cref="DodgeRadius"/>, stronger the closer it is.</summary>
        private Vector2 Dodge(GameWorld world, Vector2 angel)
        {
            var push = Vector2.zero;
            foreach (var enemy in world.Enemies)
            {
                if (!enemy.IsAlive || !enemy.InWorld || enemy.State == EnemyState.Grabbed)
                {
                    continue;
                }

                var offset = angel - enemy.Position.ToUnity();
                var reach = DodgeRadius + enemy.Radius;
                var distance = offset.magnitude;
                if (distance < reach)
                {
                    var direction = distance > 0.0001f ? offset / distance : Vector2.up;
                    push += direction * (reach - distance) * DodgeStrength;
                }
            }

            return push;
        }

        private Vector2 Inset(Rect arena, Vector2 point) =>
            new Vector2(
                Mathf.Clamp(point.x, arena.xMin + EdgeMargin * 0.5f, arena.xMax - EdgeMargin * 0.5f),
                Mathf.Clamp(point.y, arena.yMin + EdgeMargin * 0.5f, arena.yMax - EdgeMargin * 0.5f));

        private static float EdgeDistance(Rect arena, Vector2 point) =>
            Mathf.Min(Mathf.Min(point.x - arena.xMin, arena.xMax - point.x), Mathf.Min(point.y - arena.yMin, arena.yMax - point.y));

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
