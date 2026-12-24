using UnityEngine;

namespace SymphonyFramework.Samples.ActionGameSample
{
    /// <summary> 画像と音の参照をまとめたアセット。 </summary>
    /// <remarks> 素材はすべてこのサンプルのために作ったもので、CC0で自由に使える。 </remarks>
    public sealed class ActionGameSample_Catalog : ScriptableObject
    {
        [Header("画像")]
        [SerializeField, Tooltip("立っているときのプレイヤー。")]
        private Sprite _playerIdle;

        [SerializeField, Tooltip("走っているときに順に切り替えるプレイヤー。")]
        private Sprite[] _playerRun;

        [SerializeField, Tooltip("空中にいるプレイヤー。")]
        private Sprite _playerJump;

        [SerializeField, Tooltip("順に切り替える敵。")]
        private Sprite[] _enemy;

        [SerializeField, Tooltip("コイン。")]
        private Sprite _coin;

        [SerializeField, Tooltip("草の生えた地面。")]
        private Sprite _grass;

        [SerializeField, Tooltip("地中。")]
        private Sprite _dirt;

        [SerializeField, Tooltip("空中の足場。")]
        private Sprite _brick;

        [SerializeField, Tooltip("触れるとミスになる針。")]
        private Sprite _spike;

        [SerializeField, Tooltip("ゴールの旗。")]
        private Sprite _goal;

        [SerializeField, Tooltip("背景の雲。")]
        private Sprite _cloud;

        [Header("音")]
        [SerializeField, Tooltip("繰り返し流すBGM。")]
        private AudioClip _bgm;

        [SerializeField, Tooltip("ジャンプの音。")]
        private AudioClip _jumpSe;

        [SerializeField, Tooltip("コインを取った音。")]
        private AudioClip _coinSe;

        [SerializeField, Tooltip("敵を踏んだ音。")]
        private AudioClip _stompSe;

        [SerializeField, Tooltip("ミスの音。")]
        private AudioClip _missSe;

        [SerializeField, Tooltip("ゴールの音。")]
        private AudioClip _clearSe;

        public Sprite PlayerIdle => _playerIdle;
        public Sprite[] PlayerRun => _playerRun;
        public Sprite PlayerJump => _playerJump;
        public Sprite[] Enemy => _enemy;
        public Sprite Coin => _coin;
        public Sprite Grass => _grass;
        public Sprite Dirt => _dirt;
        public Sprite Brick => _brick;
        public Sprite Spike => _spike;
        public Sprite Goal => _goal;
        public Sprite Cloud => _cloud;
        public AudioClip Bgm => _bgm;
        public AudioClip JumpSe => _jumpSe;
        public AudioClip CoinSe => _coinSe;
        public AudioClip StompSe => _stompSe;
        public AudioClip MissSe => _missSe;
        public AudioClip ClearSe => _clearSe;
    }
}
