using System;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using NotMyBag.Rules;
using UnityEngine;

namespace NotMyBag.Client
{
    /// <summary>What a person, or a bot, wants to do this frame. Angles in degrees.</summary>
    public struct WalkInput
    {
        /// <summary>X to the right, Y forward. Longer than 1 counts as 1.</summary>
        public Vector2 Move;
        public float Yaw, Pitch;
        public bool Run, Crouch;
    }

    /// <summary>
    /// First-person movement. The owner moves their own body and PoseSync shows it to the others.
    /// Only the owner's copy collides, so players walk through each other and nobody can block a door.
    /// </summary>
    public sealed class Walker : NetworkBehaviour
    {
        public const int WatcherSeat = 6;
        public const float Height = 1.7f, CrouchHeight = 1.1f, Radius = 0.25f, FieldOfView = 70f, FacingCamera = 180f;
        private const float EyeBelowTop = 0.12f, CrouchSeconds = 0.15f, SteepestLook = 85f;

        private static readonly RulesConfig Config = new RulesConfig();

        [SerializeField] private CharacterController _controller;
        [SerializeField] private Transform _body;
        [SerializeField] private PoseSync _pose;

        private static bool _hasMouse;

        private readonly SyncVar<int> _seat = new SyncVar<int>(-1);
        private Transform _camera;
        private WalkInput _input;
        private float _height = Height;
        private bool _bodyShown;

        /// <summary>The player of this window, or null outside a match.</summary>
        public static Walker Mine { get; private set; }

        /// <summary>Every player that this window sees.</summary>
        public static List<Walker> All { get; } = new List<Walker>();
        /// <summary>What the others see of this player.</summary>
        public Transform Body => _body;
        public bool IsMoving => _input.Move.sqrMagnitude > 0.01f;

        /// <summary>Replaces the keyboard and mouse, for checks and bots.</summary>
        public Func<WalkInput> Driver { get; set; }
        /// <summary>Height now: between standing and crouching while it changes.</summary>
        public float CurrentHeight => _height;
        /// <summary>From 0, different for each player. Only the host sets it. -1 until it arrives.</summary>
        public int Seat { get => _seat.Value; set => _seat.Value = value; }
        /// <summary>Index in TrainPlan.Rooms, or -1 outside the train.</summary>
        public int Room => TrainPlan.RoomAt(transform.position.x, transform.position.z);

        /// <summary>Holds the player of this window in place. They can still look around.</summary>
        public static bool Frozen { get; set; }

        /// <summary>False with a tray in the hand of the player of this window.</summary>
        public static bool CanRun { get; set; } = true;

        /// <summary>A still camera that looks at everybody, in place of the eyes of this player. Null while they walk.</summary>
        public static Pose? Watching { get; set; }

        /// <summary>In front of the still camera people face it, and only this much of what the mouse does is left, in degrees to each side, for the head.</summary>
        public static float HeadTurn { get; set; }

        /// <summary>People move only while the window has the mouse. Otherwise it is free for the menus.</summary>
        public static bool HasMouse
        {
            get => _hasMouse;
            set
            {
                _hasMouse = value;
                Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !value;
            }
        }

        // Chosen to stay apart for people with any kind of colour blindness. A shape always goes with the colour.
        private static readonly Color[] SeatColours =
        {
            new Color32(0x14, 0x98, 0xF8, 255), new Color32(0x2C, 0x80, 0x68, 255), new Color32(0xF8, 0xEC, 0x74, 255),
            new Color32(0xE6, 0x74, 0x14, 255), new Color32(0x80, 0x5C, 0x8C, 255), new Color32(0xF8, 0xB0, 0xC8, 255)
        };

        /// <summary>Which of the six colours, and shapes, each seat has.</summary>
        public static Func<int, int> ColourOf { get; set; } = seat => seat % SeatColours.Length;

        /// <param name="colour">From 0 to 5.</param>
        public static Color Colour(int colour) => SeatColours[colour];

        public static Color SeatColour(int seat) => seat < 0 ? Color.grey : SeatColours[ColourOf(seat)];

        public override void OnStartClient()
        {
            // On the host, somebody who came and left within a moment is already gone when their body would start.
            if (this == null) return;
            All.Add(this);
            _bodyShown = true;
            _seat.OnChange += OnSeat;
            Paint();
            _controller.enabled = IsOwner;
            if (!IsOwner) return;
            Mine = this;
            _input.Yaw = transform.eulerAngles.y;
            _camera = Camera.main.transform;
            // The default would cut holes in a wall that the player touches.
            Camera.main.nearClipPlane = 0.05f;
            UseSettings();
            Settings.Changed += UseSettings;
        }

        public override void OnStopClient()
        {
            All.Remove(this);
            _seat.OnChange -= OnSeat;
            if (Mine != this) return;
            Settings.Changed -= UseSettings;
            Mine = null;
            HasMouse = false;
        }

        // On trial the camera is not theirs.
        private static void UseSettings()
        {
            if (Watching == null) Camera.main.fieldOfView = Settings.Now.FieldOfView;
        }

        private void OnSeat(int before, int now, bool asServer) => Paint();

        /// <summary>After ColourOf has other answers.</summary>
        public static void PaintAll()
        {
            foreach (var walker in All) walker.Paint();
        }

        private void Paint()
        {
            if (_body == null) return;
            foreach (var part in _body.GetComponentsInChildren<Renderer>()) part.material.color = SeatColour(Seat);
        }

        private void Update()
        {
            if (!IsClientStarted) return;
            if (IsOwner) Move();
            // Somebody who only watches has a seat after the last, and no body.
            var show = Seat < WatcherSeat && (!IsOwner || Watching.HasValue);
            if (_bodyShown != show)
            {
                _bodyShown = show;
                foreach (var part in _body.GetComponentsInChildren<Renderer>()) part.enabled = _bodyShown;
            }
            var target = _pose.Crouching ? CrouchHeight : Height;
            _height = Mathf.MoveTowards(_height, target, (Height - CrouchHeight) / CrouchSeconds * Time.deltaTime);
            _body.localScale = new Vector3(1f, _height / Height, 1f);
        }

        private void LateUpdate()
        {
            if (!IsClientStarted || !IsOwner) return;
            var (at, look) = Watching is { } still ? (still.position, still.rotation) : (transform.position + Vector3.up * (_height - EyeBelowTop), Quaternion.Euler(_input.Pitch, _input.Yaw, 0f));
            _camera.SetPositionAndRotation(at + look * Effects.Shaking, look);
        }

        private void Move()
        {
            if (Driver != null) _input = Driver(); else ReadPerson();
            if (Frozen) _input.Move = Vector2.zero;
            if (Frozen && Watching.HasValue) _input.Yaw = FacingCamera + Mathf.Clamp(Mathf.DeltaAngle(FacingCamera, _input.Yaw), -HeadTurn, HeadTurn);
            transform.rotation = Quaternion.Euler(0f, _input.Yaw, 0f);
            _pose.Crouching = _input.Crouch;

            var mmPerSecond = _input.Crouch ? Config.CrouchMmPerSecond : _input.Run && CanRun ? Config.RunMmPerSecond : Config.WalkMmPerSecond;
            var move = Vector2.ClampMagnitude(_input.Move, 1f) * (mmPerSecond / 1000f);
            _controller.SimpleMove(transform.rotation * new Vector3(move.x, 0f, move.y));
        }

        /// <summary>Only for the player of this window. The others see it as a very quick step.</summary>
        public void PlaceAt(float x, float z, float yaw, float pitch)
        {
            // An enabled controller puts the player back where they were.
            _controller.enabled = false;
            transform.position = new Vector3(x, 0.05f, z);
            _controller.enabled = true;
            (_input.Yaw, _input.Pitch) = (yaw, pitch);
        }

        private void ReadPerson()
        {
            _input.Move = Vector2.zero;
            if (!HasMouse || !Application.isFocused) return;
            if (Controls.Pressed(Act.Menu))
            {
                HasMouse = false;
                return;
            }
            _input.Move = Controls.Move;
            _input.Run = Controls.Runs(IsMoving);
            _input.Crouch = Controls.Crouches();
            var look = Controls.Look;
            // Whoever sees themselves from the front expects a mirror.
            _input.Yaw = Mathf.Repeat(_input.Yaw + (Watching.HasValue ? -look.x : look.x), 360f);
            _input.Pitch = Mathf.Clamp(_input.Pitch - look.y, -SteepestLook, SteepestLook);
        }
    }
}
