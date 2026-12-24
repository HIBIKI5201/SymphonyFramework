using SymphonyFramework.FermataModule;

using UnityEngine;

namespace SymphonyFramework.Samples.ActionGameSample
{
    /// <summary> 壁か足場の端で折り返す敵。ポーズ中は止まる。 </summary>
    public sealed class ActionGameSample_Enemy : MonoBehaviour, IActionGameSample_Gameplay
    {
        private const float SPEED = 1.6f;
        private const float FRAMES_PER_SECOND = 4f;

        private static readonly Vector2 Size = new(0.8f, 0.6f);

        private ActionGameSample_TileMap _map;
        private Sprite[] _sprites;
        private SpriteRenderer _renderer;
        private Vector2 _home;
        private float _direction = -1f;
        private float _time;
        private bool _isPaused;

        /// <summary> 当たり判定の範囲。 </summary>
        public Rect Bounds => new((Vector2)transform.position - new Vector2(Size.x, 1f) * 0.5f, Size);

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

        /// <summary> 使う地形と画像を受け取る。 </summary>
        /// <param name="map"> 地形。 </param>
        /// <param name="sprites"> 順に切り替える画像。 </param>
        /// <param name="home"> 最初に置く場所。 </param>
        public void Setup(ActionGameSample_TileMap map, Sprite[] sprites, Vector2 home)
        {
            _map = map;
            _sprites = sprites;
            _home = home;
            _renderer = gameObject.AddComponent<SpriteRenderer>();
            _renderer.sprite = sprites[0];
            _renderer.sortingOrder = 5;
        }

        /// <summary> 最初の場所と向きへ戻す。 </summary>
        public void Respawn()
        {
            transform.position = _home;
            _direction = -1f;
            gameObject.SetActive(true);
        }

        /// <summary> 1フレーム分動かす。 </summary>
        /// <param name="deltaSeconds"> 前のフレームからの秒数。 </param>
        public void Tick(float deltaSeconds)
        {
            if (_isPaused) { return; }

            Vector2 position = transform.position;
            Vector2 next = position + new Vector2(_direction * SPEED * deltaSeconds, 0f);
            int frontX = Mathf.FloorToInt(next.x + _direction * Size.x * 0.5f);
            int y = Mathf.FloorToInt(position.y);

            if (_map.IsSolid(frontX, y) || !_map.IsSolid(frontX, y - 1)) { _direction = -_direction; }
            else { transform.position = next; }

            _time += deltaSeconds;
            _renderer.flipX = _direction > 0f;
            _renderer.sprite = _sprites[(int)(_time * FRAMES_PER_SECOND) % _sprites.Length];
        }
    }
}
