using System;
using MindAttic.Chain.Core;
using UnityEngine;

namespace MindAttic.Chain
{
    /// <summary>
    /// One seat's input: it owns that seat's <see cref="ChainControls"/> (the Player map) and each frame turns
    /// what was pressed into the seat's commands, every one carrying the angel's player id: the mouse delta plus
    /// the gamepad stick (<see cref="SteerInput"/>, input.json) as <see cref="SteerAngel"/>, Pause as
    /// <see cref="TogglePause"/>, the grapple button as <see cref="ArmGrapple"/> / <see cref="ReleaseGrapple"/>,
    /// <c>[</c> and <c>]</c> as <see cref="ChangeChainLength"/>, F as <see cref="ToggleFollow"/>, U as <see cref="SkinLinks"/>, M as <see cref="ToggleMaceMode"/>, Insert/Delete,
    /// Home/End and PageUp/PageDown as <see cref="TuneChain"/> (resistance, gravity, spring), Minus and Equals held
    /// as <see cref="ChangeGameSpeed"/>, R as <see cref="ResetGame"/> and Escape as <see cref="QuitGame"/>. J turns the stick off and on (Form1.vb's joystick toggle), which is this seat's
    /// own input and no command. While the session's <see cref="InputGate"/> holds input back (the scripter is open, or a
    /// script runs, U.CHN-T61) the held parts go unread (<see cref="Suspend"/>). It never changes the world itself: it calls
    /// the seat's components, which submit.
    /// Sits beside the <see cref="AngelController"/>, which requires it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeatInput : MonoBehaviour
    {
        /// <summary>One frame of a seat's input, as the actions read it (or as a test sets it).</summary>
        public struct Frame
        {
            public Vector2 MouseDelta;
            public Vector2 Stick;
            public bool GrappleHeld;
            public bool ChainShorter;
            public bool ChainLonger;
            public bool ToggleFollow;
            /// <summary>U (Form1.vb's gem link skins).</summary>
            public bool SkinLinks;
            /// <summary>M (the rebuild's mace skin debug key).</summary>
            public bool ToggleMaceMode;
            public bool Pause;
            /// <summary>Escape (Form1.vb quits).</summary>
            public bool Quit;
            public bool Reset;
            public bool ToggleJoystick;
            /// <summary>Insert and Delete.</summary>
            public bool ResistanceUp;
            public bool ResistanceDown;
            /// <summary>Home (gravity's y down a step) and End (up a step).</summary>
            public bool GravityDown;
            public bool GravityUp;
            /// <summary>PageUp and PageDown.</summary>
            public bool SpringUp;
            public bool SpringDown;
            /// <summary>Minus and Equals, held (Input.vb polls them every frame).</summary>
            public bool GameSpeedDown;
            public bool GameSpeedUp;
        }

        private AngelController _angel;
        private ChainControls _controls;
        private SteerInput _steering;

        public AngelController Angel => _angel != null ? _angel : _angel = GetComponent<AngelController>();

        /// <summary>This seat's actions (built on first use).</summary>
        public ChainControls Controls => _controls ?? (_controls = new ChainControls());

        /// <summary>How the stick adds to the mouse (input.json through the session's settings).</summary>
        public SteerInput Steering
        {
            get
            {
                if (_steering == null)
                {
                    var settings = Angel != null && Angel.Session != null ? Angel.Session.Settings : SettingsStore.Current;
                    _steering = new SteerInput(settings.Steering);
                }

                return _steering;
            }
        }

        /// <summary>
        /// While set, this seat plays itself: each frame's input comes from here (given the frame's real length, which runs on while paused) and goes
        /// through <see cref="Dispatch"/> like a player's. Any real input clears it and hands the seat back
        /// (<see cref="AutopilotEnded"/>); an Escape that does so ends the autopilot instead of quitting.
        /// </summary>
        public Func<float, Frame> Autopilot { get; set; }

        /// <summary>Raised when real input took the seat back from the <see cref="Autopilot"/>.</summary>
        public event Action AutopilotEnded;

        /// <summary>Whether the gamepad stick steers (Input.vb's bJoystick; J toggles it).</summary>
        public bool JoystickEnabled => Steering.JoystickEnabled;

        /// <summary>Form1.vb's J. Returns the new state.</summary>
        public bool ToggleJoystick() => Steering.ToggleJoystick();

        /// <summary>What the Player map reads this frame.</summary>
        public Frame Read()
        {
            var c = Controls;
            return new Frame
            {
                MouseDelta = c.Steer.ReadValue<Vector2>(),
                Stick = c.SteerStick.ReadValue<Vector2>(),
                GrappleHeld = c.Grapple.IsPressed(),
                ChainShorter = c.ChainShorter.WasPressedThisFrame(),
                ChainLonger = c.ChainLonger.WasPressedThisFrame(),
                ToggleFollow = c.ToggleFollow.WasPressedThisFrame(),
                SkinLinks = c.SkinLinks.WasPressedThisFrame(),
                ToggleMaceMode = c.ToggleMaceMode.WasPressedThisFrame(),
                Pause = c.Pause.WasPressedThisFrame(),
                Quit = c.Quit.WasPressedThisFrame(),
                Reset = c.Reset.WasPressedThisFrame(),
                ToggleJoystick = c.ToggleJoystick.WasPressedThisFrame(),
                ResistanceUp = c.ResistanceUp.WasPressedThisFrame(),
                ResistanceDown = c.ResistanceDown.WasPressedThisFrame(),
                GravityDown = c.GravityDown.WasPressedThisFrame(),
                GravityUp = c.GravityUp.WasPressedThisFrame(),
                SpringUp = c.SpringUp.WasPressedThisFrame(),
                SpringDown = c.SpringDown.WasPressedThisFrame(),
                GameSpeedDown = c.GameSpeedDown.IsPressed(),
                GameSpeedUp = c.GameSpeedUp.IsPressed(),
            };
        }

        /// <summary>
        /// Sends one frame's input as this seat's commands. Called from <c>Update</c> with <see cref="Read"/>;
        /// public so tests can drive it. Does nothing before the angel is seated. <paramref name="realDeltaTime"/>
        /// is the frame's unscaled length, which times a held Minus or Equals (they work paused, when
        /// <paramref name="deltaTime"/> is 0); left out, it is <paramref name="deltaTime"/>.
        /// </summary>
        public void Dispatch(Frame frame, float deltaTime, float realDeltaTime = -1f)
        {
            var angel = Angel;
            if (angel == null || angel.Session == null)
            {
                return;
            }

            var playSuspended = GameSession.PlaySuspended(angel.Session);
            frame = Suspend(frame, GameSession.KeysSuspended(angel.Session), playSuspended);

            if (frame.ToggleJoystick)
            {
                ToggleJoystick();
            }

            var steer = Steering.Combine(frame.MouseDelta.ToCore(), frame.Stick.ToCore(), deltaTime);
            angel.SendInput(steer.ToUnity(), deltaTime, frame.Pause);

            var chain = angel.Chain;
            if (chain != null)
            {
                var grapple = chain.GetComponent<GrappleController>();
                // getMouse is skipped while input is held back: the button stays as it last read.
                if (grapple != null && !playSuspended)
                {
                    grapple.SetButtonHeld(frame.GrappleHeld);
                }

                var mace = chain.GetComponent<MaceController>();
                if (mace != null)
                {
                    if (frame.ChainShorter)
                    {
                        mace.Shorten();
                    }

                    if (frame.ChainLonger)
                    {
                        mace.Lengthen();
                    }

                    if (frame.ToggleMaceMode)
                    {
                        mace.ToggleMode();
                    }
                }

                if (frame.ToggleFollow)
                {
                    chain.ToggleFollow();
                }

                if (frame.SkinLinks)
                {
                    chain.SkinLinks();
                }

                // Form1.vb's live-tuning keys, one step a press.
                Tune(chain, ChainKnob.Resistance, frame.ResistanceUp, frame.ResistanceDown);
                Tune(chain, ChainKnob.Gravity, frame.GravityUp, frame.GravityDown);
                Tune(chain, ChainKnob.Spring, frame.SpringUp, frame.SpringDown);
            }

            // Input.vb's Minus and Equals: 0.01 a frame while held, timed in real seconds.
            var speedDirection = (frame.GameSpeedUp ? 1 : 0) - (frame.GameSpeedDown ? 1 : 0);
            if (speedDirection != 0)
            {
                var held = realDeltaTime >= 0f ? realDeltaTime : deltaTime;
                angel.Session.Submit(new ChangeGameSpeed(angel.Seat, speedDirection, held));
            }

            if (frame.Reset)
            {
                angel.Session.Submit(new ResetGame(angel.Seat));
            }

            if (frame.Quit)
            {
                angel.Session.Submit(new QuitGame(angel.Seat));
            }
        }

        /// <summary>
        /// <paramref name="frame"/> with what the scripter holds back left out (U.CHN-T61). <paramref name="keys"/> (Root.vb's
        /// <c>bScripter</c>) drops Form1.vb's OnKeyDown keys: Pause, Escape, R, J, F, U, M and the live-tuning keys.
        /// <paramref name="play"/> (<c>bScripter</c> or <c>bScriptRunning</c>) drops Input.vb's getInput: the mouse and the stick,
        /// <c>[</c> and <c>]</c>, Minus and Equals (the grapple button is then left as it was, see <see cref="Dispatch"/>).
        /// </summary>
        public static Frame Suspend(Frame frame, bool keys, bool play)
        {
            if (keys)
            {
                frame.Pause = false;
                frame.Quit = false;
                frame.Reset = false;
                frame.ToggleJoystick = false;
                frame.ToggleFollow = false;
                frame.SkinLinks = false;
                frame.ToggleMaceMode = false;
                frame.ResistanceUp = frame.ResistanceDown = false;
                frame.GravityUp = frame.GravityDown = false;
                frame.SpringUp = frame.SpringDown = false;
            }

            if (play)
            {
                frame.MouseDelta = Vector2.zero;
                frame.Stick = Vector2.zero;
                frame.ChainShorter = frame.ChainLonger = false;
                frame.GameSpeedDown = frame.GameSpeedUp = false;
            }

            return frame;
        }

        private static void Tune(ChainController chain, ChainKnob knob, bool up, bool down)
        {
            if (up)
            {
                chain.Tune(knob, 1);
            }

            if (down)
            {
                chain.Tune(knob, -1);
            }
        }

        private void OnEnable() => Controls.Player.Enable();

        private void OnDisable()
        {
            if (_controls != null)
            {
                _controls.Player.Disable();
            }

            // Never leave an enemy held by a button nobody can read any more.
            var grapple = Angel != null && Angel.Chain != null ? Angel.Chain.GetComponent<GrappleController>() : null;
            if (grapple != null)
            {
                grapple.SetButtonHeld(false);
            }
        }

        private void OnDestroy()
        {
            _controls?.Dispose();
            _controls = null;
        }

        /// <summary>Whether <paramref name="frame"/> holds anything a player did: a key, the button, the mouse moved or the stick pushed.</summary>
        public static bool HasRealInput(Frame frame) =>
            frame.MouseDelta.sqrMagnitude > 4f || frame.Stick.sqrMagnitude > 0.25f || frame.GrappleHeld ||
            frame.ChainShorter || frame.ChainLonger || frame.ToggleFollow || frame.SkinLinks || frame.ToggleMaceMode ||
            frame.Pause || frame.Quit || frame.Reset || frame.ToggleJoystick ||
            frame.ResistanceUp || frame.ResistanceDown || frame.GravityDown || frame.GravityUp ||
            frame.SpringUp || frame.SpringDown || frame.GameSpeedDown || frame.GameSpeedUp;

        private void Update()
        {
            var frame = Read();
            var realDeltaTime = Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime);
            if (Autopilot != null)
            {
                if (HasRealInput(frame))
                {
                    Autopilot = null;
                    frame.Quit = false;
                    AutopilotEnded?.Invoke();
                }
                else
                {
                    frame = Autopilot(realDeltaTime);
                }
            }

            Dispatch(frame, Time.deltaTime, realDeltaTime);
        }
    }
}
