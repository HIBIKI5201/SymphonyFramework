using SymphonyFramework.FermataModule;

using UnityEngine;
using UnityEngine.InputSystem;

namespace SymphonyFramework.Samples.ActionGameSample
{
    /// <summary> 走ってジャンプするプレイヤー。ポーズ中は止まる。 </summary>
    public sealed class ActionGameSample_Player : MonoBehaviour, IActionGameSample_Gameplay
    {
        private const float RUN_SPEED = 6f;
        private const float RUN_ACCELERATION = 50f;
        private const float JUMP_SPEED = 14.5f;
        private const float STOMP_SPEED = 10f;
        private const float GRAVITY = 42f;
        private const float MAX_FALL_SPEED = 18f;

        /// <summary> ジャンプの上昇中にボタンを離したとき、残す上昇速度の割合。 </summary>
        private const float SHORT_JUMP_RATIO = 0.45f;

        /// <summary> 足場を離れた後や着地の直前でも、ジャンプを受け付ける秒数。 </summary>
        private const float JUMP_GRACE_SECONDS = 0.1f;

        /// <summary> 処理落ちした1フレームで壁を通り抜けないための、1回に進める時間の上限。 </summary>
        private const float MAX_STEP_SECONDS = 1f / 30f;

        private const float RUN_FRAMES_PER_SECOND = 10f;

        private static readonly Vector2 Size = new(0.7f, 0.9f);

        private ActionGameSample_TileMap _map;
        private ActionGameSample_Catalog _catalog;
        private ActionGameSample_Audio _audio;
        private SpriteRenderer _renderer;
        private Vector2 _velocity;
        private float _groundedGrace;
        private float _jumpGrace;
        private float _runTime;
        private bool _isPaused;

        /// <summary> 当たり判定の範囲。 </summary>
        public Rect Bounds => new((Vector2)transform.position - Size * 0.5f, Size);

        /// <summary> 落下しているか。敵を踏んだかどうかの判定に使う。 </summary>
        public bool IsFalling => _velocity.y < 0f;

        /// <summary> ポーズの通知を受け取り始める。 </summary>
        private void OnEnable()
        {
            _isPaused = Fermata.IsPaused<IActionGameSample_Gameplay>();
            Fermata.Register(this);
        }

        /// <summary> ポーズの通知を止める。 </summary>
        private void OnDisable() => Fermata.Unregister(this);

        /// <inheritdoc />
        public void Pause() => _isPaused = true;

        /// <inheritdoc />
        public void Resume() => _isPaused = false;

        /// <summary> 使う地形と素材を受け取る。 </summary>
        /// <param name="map"> 地形。 </param>
        /// <param name="catalog"> 画像と音。 </param>
        /// <param name="sound"> 音の再生先。 </param>
        public void Setup(ActionGameSample_TileMap map, ActionGameSample_Catalog catalog, ActionGameSample_Audio sound)
        {
            _map = map;
            _catalog = catalog;
            _audio = sound;
            _renderer = gameObject.AddComponent<SpriteRenderer>();
            _renderer.sprite = catalog.PlayerIdle;
            _renderer.sortingOrder = 10;
        }

        /// <summary> 開始位置へ戻す。 </summary>
        /// <param name="position"> 開始位置。 </param>
        public void Respawn(Vector2 position)
        {
            transform.position = position;
            _velocity = Vector2.zero;
            _groundedGrace = 0f;
            _jumpGrace = 0f;
            _renderer.flipX = false;
            _renderer.sprite = _catalog.PlayerIdle;
        }

        /// <summary> 敵を踏んだ反動で跳ねる。 </summary>
        public void Bounce() => _velocity.y = STOMP_SPEED;

        /// <summary> 入力を読んで1フレーム分動かす。 </summary>
        /// <param name="deltaSeconds"> 前のフレームからの秒数。 </param>
        public void Tick(float deltaSeconds)
        {
            if (_isPaused) { return; }

            deltaSeconds = Mathf.Min(deltaSeconds, MAX_STEP_SECONDS);
            ReadInput(out float direction, out bool isJumpPressed, out bool isJumpHeld);

            _groundedGrace -= deltaSeconds;
            _jumpGrace = isJumpPressed ? JUMP_GRACE_SECONDS : _jumpGrace - deltaSeconds;
            _velocity.x = Mathf.MoveTowards(_velocity.x, direction * RUN_SPEED, RUN_ACCELERATION * deltaSeconds);

            if (_jumpGrace > 0f && _groundedGrace > 0f)
            {
                _velocity.y = JUMP_SPEED;
                _jumpGrace = 0f;
                _groundedGrace = 0f;
                _audio.PlaySe(_catalog.JumpSe);
            }

            float gravity = _velocity.y > 0f && !isJumpHeld ? GRAVITY / SHORT_JUMP_RATIO : GRAVITY;
            _velocity.y = Mathf.Max(_velocity.y - gravity * deltaSeconds, -MAX_FALL_SPEED);

            transform.position = _map.Move(
                transform.position,
                Size,
                _velocity * deltaSeconds,
                out bool isBlockedX,
                out bool isBlockedY);

            if (isBlockedX) { _velocity.x = 0f; }

            if (isBlockedY)
            {
                if (_velocity.y < 0f) { _groundedGrace = JUMP_GRACE_SECONDS; }

                _velocity.y = 0f;
            }

            UpdateSprite(direction, deltaSeconds);
        }

        /// <summary> キーボードとゲームパッドの入力をまとめる。 </summary>
        /// <param name="direction"> 左なら-1、右なら1、どちらでもなければ0。 </param>
        /// <param name="isJumpPressed"> このフレームにジャンプを押したか。 </param>
        /// <param name="isJumpHeld"> ジャンプを押し続けているか。 </param>
        private static void ReadInput(out float direction, out bool isJumpPressed, out bool isJumpHeld)
        {
            direction = 0f;
            isJumpPressed = false;
            isJumpHeld = false;

            if (Keyboard.current is { } keyboard)
            {
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) { direction -= 1f; }

                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) { direction += 1f; }

                isJumpPressed = keyboard.spaceKey.wasPressedThisFrame
                    || keyboard.wKey.wasPressedThisFrame
                    || keyboard.upArrowKey.wasPressedThisFrame;
                isJumpHeld = keyboard.spaceKey.isPressed || keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed;
            }

            if (Gamepad.current is { } gamepad)
            {
                float stick = gamepad.leftStick.ReadValue().x + gamepad.dpad.ReadValue().x;
                if (Mathf.Abs(stick) > 0.3f) { direction = Mathf.Sign(stick); }

                isJumpPressed |= gamepad.buttonSouth.wasPressedThisFrame;
                isJumpHeld |= gamepad.buttonSouth.isPressed;
            }

            direction = Mathf.Clamp(direction, -1f, 1f);
        }

        /// <summary> 向きと動きに合う画像へ変える。 </summary>
        /// <param name="direction"> 入力している向き。 </param>
        /// <param name="deltaSeconds"> 進める秒数。 </param>
        private void UpdateSprite(float direction, float deltaSeconds)
        {
            if (direction != 0f) { _renderer.flipX = direction < 0f; }

            if (_groundedGrace <= 0f)
            {
                _renderer.sprite = _catalog.PlayerJump;
                return;
            }

            _runTime = direction == 0f ? 0f : _runTime + deltaSeconds;
            int frame = (int)(_runTime * RUN_FRAMES_PER_SECOND) % _catalog.PlayerRun.Length;
            _renderer.sprite = direction == 0f ? _catalog.PlayerIdle : _catalog.PlayerRun[frame];
        }
    }
}
