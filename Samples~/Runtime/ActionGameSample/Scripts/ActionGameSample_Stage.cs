using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using SymphonyFramework.AttaccaModule;
using SymphonyFramework.FermataModule;
using SymphonyFramework.PartituraModule;
using SymphonyFramework.Utility;

using UnityEngine;

namespace SymphonyFramework.Samples.ActionGameSample
{
    /// <summary>
    ///     1ステージの地形、敵、コインを作り、当たり判定を行う。
    /// </summary>
    /// <remarks>
    ///     シーンのルートに置くと、ロード時に<see cref="IInjectable{T0,T1,T2}" />の依存が渡され、
    ///     続けて<see cref="IInitializeAsync" />の処理が終わるまでロードの完了が待たされる。
    ///     そのため、画面が明るくなった時点で地形は必ず揃っている。
    /// </remarks>
    public sealed class ActionGameSample_Stage : MonoBehaviour,
        IInjectable<ActionGameSample_Session, ActionGameSample_Audio, ActionGameSample_Catalog>,
        IInitializeAsync
    {
        /// <summary> 1フレームに作る列の数。ロード中に画面を止めないよう、少しずつ作る。 </summary>
        private const int COLUMNS_PER_FRAME = 12;

        private const float COIN_POP_HEIGHT = 1.2f;
        private const float COIN_POP_SECONDS = 0.25f;
        private const float CLOUD_INTERVAL = 9f;

        [SerializeField, TextArea(10, 12), Tooltip("ステージの地形。文字の意味はActionGameSample_TileMapにある。")]
        private string _layout;

        [SerializeField, Tooltip("背景の色。")]
        private Color _skyColor = new(0.45f, 0.75f, 0.95f);

        private readonly List<ActionGameSample_Enemy> _enemies = new();
        private readonly List<SpriteRenderer> _coins = new();
        private readonly List<Vector2> _coinPositions = new();
        private readonly List<Rect> _spikes = new();
        private readonly List<Rect> _goals = new();

        private ActionGameSample_Session _session;
        private ActionGameSample_Audio _audio;
        private ActionGameSample_Catalog _catalog;
        private ActionGameSample_TileMap _map;
        private ActionGameSample_Player _player;
        private Camera _camera;

        /// <inheritdoc />
        Task IInitializeAsync.InitializeTask { get; set; }

        /// <inheritdoc />
        public void Inject(
            ActionGameSample_Session session,
            ActionGameSample_Audio sound,
            ActionGameSample_Catalog catalog)
        {
            _session = session;
            _audio = sound;
            _catalog = catalog;
        }

        /// <inheritdoc />
        async Task IInitializeAsync.InitializeAsync()
        {
            _map = new ActionGameSample_TileMap(_layout);
            await BuildTilesAsync(destroyCancellationToken);
            BuildActors();
            _session.AttemptStarted += Restart;
        }

        /// <summary> 購読を解除する。 </summary>
        private void OnDestroy()
        {
            if (_session != null) { _session.AttemptStarted -= Restart; }
        }

        /// <summary> 挑戦中だけ、時間、プレイヤー、敵を進めて当たりを調べる。 </summary>
        private void Update()
        {
            // 依存が渡される前と、ステージの切り替え中は動かさない。
            if (_player == null || !_player.gameObject.activeSelf || !_session.IsPlaying) { return; }

            if (Fermata.IsPaused<IActionGameSample_Gameplay>()) { return; }

            _session.Tick(Time.deltaTime);

            // 時間切れになったフレームで、コインを取ったりゴールしたりさせない。
            if (!_session.IsPlaying)
            {
                _audio.PlaySe(_catalog.MissSe);
                return;
            }

            _player.Tick(Time.deltaTime);

            foreach (ActionGameSample_Enemy enemy in _enemies)
            {
                if (enemy.gameObject.activeSelf) { enemy.Tick(Time.deltaTime); }
            }

            CheckCoins();
            CheckOutcome();
        }

        /// <summary> プレイヤーの移動が終わってから、カメラを追従させる。 </summary>
        private void LateUpdate()
        {
            if (_player == null || !_player.gameObject.activeSelf) { return; }

            FollowPlayer();
        }

        /// <summary> 動くものをすべて最初の状態へ戻す。 </summary>
        private void Restart()
        {
            foreach (ActionGameSample_Enemy enemy in _enemies) { enemy.Respawn(); }

            for (int i = 0; i < _coins.Count; i++)
            {
                _coins[i].transform.position = _coinPositions[i];
                _coins[i].color = Color.white;
                _coins[i].gameObject.SetActive(true);
            }

            foreach (Vector2 start in _map.Find(ActionGameSample_TileMap.START)) { _player.Respawn(start); }

            _player.gameObject.SetActive(true);
            _camera = Camera.main;
            _camera.backgroundColor = _skyColor;
            FollowPlayer();
        }

        /// <summary> 重なっているコインを取る。 </summary>
        private void CheckCoins()
        {
            Rect bounds = _player.Bounds;

            for (int i = 0; i < _coins.Count; i++)
            {
                // 取った後の演出中のコインは、表示されていても対象にしない。
                bool isAvailable = _coins[i].gameObject.activeSelf && _coins[i].color.a >= 1f;
                if (!isAvailable || !bounds.Overlaps(CreateRect(_coinPositions[i], 0.6f))) { continue; }

                _session.AddCoin();
                _audio.PlaySe(_catalog.CoinSe);
                PopCoinAsync(_coins[i], _coinPositions[i]).Forget();
            }
        }

        /// <summary> ゴール、敵、針、落下を調べ、当てはまれば挑戦を終える。 </summary>
        private void CheckOutcome()
        {
            Rect bounds = _player.Bounds;

            if (_goals.Exists(goal => bounds.Overlaps(goal)))
            {
                Finish(ActionGameSample_ResultEnum.Cleared, _catalog.ClearSe);
                return;
            }

            foreach (ActionGameSample_Enemy enemy in _enemies)
            {
                if (!enemy.gameObject.activeSelf || !bounds.Overlaps(enemy.Bounds)) { continue; }

                // 地面に立っている間は落下速度が0になるため、落下中なら上から来たことになる。
                if (_player.IsFalling)
                {
                    enemy.gameObject.SetActive(false);
                    _player.Bounce();
                    _audio.PlaySe(_catalog.StompSe);
                    continue;
                }

                Finish(ActionGameSample_ResultEnum.Missed, _catalog.MissSe);
                return;
            }

            bool isOnSpike = _spikes.Exists(spike => bounds.Overlaps(spike));
            if (isOnSpike || bounds.yMax < 0f) { Finish(ActionGameSample_ResultEnum.Missed, _catalog.MissSe); }
        }

        /// <summary> 挑戦を終え、終わり方に合う音を鳴らす。 </summary>
        /// <param name="result"> 終わり方。 </param>
        /// <param name="se"> 鳴らす音。 </param>
        private void Finish(ActionGameSample_ResultEnum result, AudioClip se)
        {
            if (_session.TryFinishAttempt(result)) { _audio.PlaySe(se); }
        }

        /// <summary> コインを浮かせながら消す。ポーズ中は演出も止まる。 </summary>
        /// <param name="coin"> 取ったコイン。 </param>
        /// <param name="origin"> 元の場所。 </param>
        /// <returns> 演出の終わりを待つタスク。 </returns>
        private async SymphonyTask PopCoinAsync(SpriteRenderer coin, Vector2 origin)
        {
            // 補間の最初の1回を待たずに、取った印を付ける。
            coin.color = new Color(1f, 1f, 1f, 0.99f);

            await Tween.PausableTweening<float, IActionGameSample_Gameplay>(
                0f,
                ratio =>
                {
                    coin.transform.position = origin + Vector2.up * (ratio * COIN_POP_HEIGHT);
                    coin.color = new Color(1f, 1f, 1f, Mathf.Min(0.99f, 1f - ratio));
                },
                1f,
                COIN_POP_SECONDS,
                token: destroyCancellationToken);

            coin.gameObject.SetActive(false);
        }

        /// <summary> 地形と背景を、複数のフレームに分けて作る。 </summary>
        /// <param name="token"> シーンが破棄されたら止めるトークン。 </param>
        private async SymphonyTask BuildTilesAsync(CancellationToken token)
        {
            for (int x = 0; x < _map.Width; x++)
            {
                for (int y = 0; y < _map.Height; y++)
                {
                    Vector2 position = new(x + 0.5f, y + 0.5f);

                    switch (_map.GetTile(x, y))
                    {
                        case ActionGameSample_TileMap.GROUND:
                            bool isSurface = _map.GetTile(x, y + 1) != ActionGameSample_TileMap.GROUND;
                            CreateSprite("Ground", isSurface ? _catalog.Grass : _catalog.Dirt, position, 0);
                            break;

                        case ActionGameSample_TileMap.PLATFORM:
                            CreateSprite("Platform", _catalog.Brick, position, 0);
                            break;

                        case ActionGameSample_TileMap.SPIKE:
                            CreateSprite("Spike", _catalog.Spike, position, 1);
                            _spikes.Add(new Rect(x + 0.2f, y, 0.6f, 0.5f));
                            break;
                    }
                }

                if (x % COLUMNS_PER_FRAME == COLUMNS_PER_FRAME - 1)
                {
                    await UnityEngine.Awaitable.NextFrameAsync(token);
                }
            }

            for (float x = 3f; x < _map.Width; x += CLOUD_INTERVAL)
            {
                CreateSprite("Cloud", _catalog.Cloud, new Vector2(x, _map.Height - 2f + Mathf.Sin(x)), -10);
            }
        }

        /// <summary> コイン、敵、ゴール、プレイヤーを作る。挑戦が始まるまでは隠しておく。 </summary>
        private void BuildActors()
        {
            foreach (Vector2 position in _map.Find(ActionGameSample_TileMap.COIN))
            {
                _coins.Add(CreateSprite("Coin", _catalog.Coin, position, 2));
                _coinPositions.Add(position);
            }

            foreach (Vector2 position in _map.Find(ActionGameSample_TileMap.ENEMY))
            {
                ActionGameSample_Enemy enemy = CreateActor<ActionGameSample_Enemy>("Enemy", position);
                enemy.Setup(_map, _catalog.Enemy, position);
                _enemies.Add(enemy);
            }

            foreach (Vector2 position in _map.Find(ActionGameSample_TileMap.GOAL))
            {
                CreateSprite("Goal", _catalog.Goal, position, 1);
                _goals.Add(CreateRect(position, 0.8f));
            }

            _player = CreateActor<ActionGameSample_Player>("Player", Vector2.zero);
            _player.Setup(_map, _catalog, _audio);
            _player.gameObject.SetActive(false);
        }

        /// <summary> カメラをプレイヤーに合わせる。ステージの外は映さない。 </summary>
        private void FollowPlayer()
        {
            float halfWidth = _camera.orthographicSize * _camera.aspect;
            float x = _map.Width <= halfWidth * 2f
                ? _map.Width * 0.5f
                : Mathf.Clamp(_player.transform.position.x, halfWidth, _map.Width - halfWidth);

            _camera.transform.position = new Vector3(x, _map.Height * 0.5f, _camera.transform.position.z);
        }

        /// <summary> このステージのシーンに、動くものを作る。 </summary>
        /// <typeparam name="T"> 付けるコンポーネント。 </typeparam>
        /// <param name="actorName"> GameObjectの名前。 </param>
        /// <param name="position"> 置く場所。 </param>
        /// <returns> 作ったコンポーネント。 </returns>
        private T CreateActor<T>(string actorName, Vector2 position)
            where T : UnityEngine.Component
        {
            GameObject actor = new(actorName);
            actor.transform.SetParent(transform, worldPositionStays: false);
            actor.transform.position = position;
            return actor.AddComponent<T>();
        }

        /// <summary> このステージのシーンに、画像を置く。 </summary>
        /// <param name="spriteName"> GameObjectの名前。 </param>
        /// <param name="sprite"> 画像。 </param>
        /// <param name="position"> 置く場所。 </param>
        /// <param name="order"> 描く順番。大きいほど手前。 </param>
        /// <returns> 作ったSpriteRenderer。 </returns>
        private SpriteRenderer CreateSprite(string spriteName, Sprite sprite, Vector2 position, int order)
        {
            SpriteRenderer spriteRenderer = CreateActor<SpriteRenderer>(spriteName, position);
            spriteRenderer.sprite = sprite;
            spriteRenderer.sortingOrder = order;
            return spriteRenderer;
        }

        /// <summary> 中心と一辺の長さから正方形を作る。 </summary>
        /// <param name="center"> 中心。 </param>
        /// <param name="size"> 一辺の長さ。 </param>
        /// <returns> 正方形。 </returns>
        private static Rect CreateRect(Vector2 center, float size) =>
            new(center.x - size * 0.5f, center.y - size * 0.5f, size, size);
    }
}
