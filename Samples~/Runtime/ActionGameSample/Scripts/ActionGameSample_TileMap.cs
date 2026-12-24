using System;
using System.Collections.Generic;

using UnityEngine;

namespace SymphonyFramework.Samples.ActionGameSample
{
    /// <summary>
    ///     文字で書いたステージの地形と、地形との当たり判定。1マスは1ユニット。
    /// </summary>
    /// <remarks>
    ///     # は地面、= は足場、^ は針、o はコイン、E は敵、P は開始位置、G はゴール、それ以外は空き。
    ///     左下のマスの中心が (0.5, 0.5) になる。
    /// </remarks>
    public sealed class ActionGameSample_TileMap
    {
        public const char GROUND = '#';
        public const char PLATFORM = '=';
        public const char SPIKE = '^';
        public const char COIN = 'o';
        public const char ENEMY = 'E';
        public const char START = 'P';
        public const char GOAL = 'G';

        /// <summary> 接しているだけのマスを、重なりとして扱わないための余白。 </summary>
        private const float SKIN = 0.001f;

        private readonly string[] _rows;

        /// <summary> 改行で区切った文字列を読む。最初の行が一番上になる。 </summary>
        /// <param name="text"> ステージを表す文字列。 </param>
        public ActionGameSample_TileMap(string text)
        {
            _rows = (text ?? throw new ArgumentNullException(nameof(text)))
                .Replace("\r", string.Empty)
                .Trim('\n')
                .Split('\n');

            foreach (string row in _rows) { Width = Math.Max(Width, row.Length); }
        }

        public int Width { get; }
        public int Height => _rows.Length;

        /// <summary> マスの文字を返す。 </summary>
        /// <param name="x"> 左からの番号。 </param>
        /// <param name="y"> 下からの番号。 </param>
        /// <returns> マスの文字。範囲外は空き。 </returns>
        public char GetTile(int x, int y)
        {
            if (y < 0 || y >= Height || x < 0) { return ' '; }

            string row = _rows[Height - 1 - y];
            return x < row.Length ? row[x] : ' ';
        }

        /// <summary> 通り抜けられないマスかを返す。左右の端は壁、上下の端は空きとして扱う。 </summary>
        /// <param name="x"> 左からの番号。 </param>
        /// <param name="y"> 下からの番号。 </param>
        /// <returns> 通り抜けられないならtrue。 </returns>
        public bool IsSolid(int x, int y) =>
            x < 0 || x >= Width || GetTile(x, y) is GROUND or PLATFORM;

        /// <summary> 指定した文字のマスの中心を、左下から順に返す。 </summary>
        /// <param name="tile"> 探す文字。 </param>
        /// <returns> マスの中心。 </returns>
        public IEnumerable<Vector2> Find(char tile)
        {
            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    if (GetTile(x, y) == tile) { yield return new Vector2(x + 0.5f, y + 0.5f); }
                }
            }
        }

        /// <summary> 四角形を動かし、地形にぶつかった所で止める。1回の移動は1マス未満にする。 </summary>
        /// <param name="center"> 動かす前の中心。 </param>
        /// <param name="size"> 四角形の大きさ。 </param>
        /// <param name="delta"> 動かす量。 </param>
        /// <param name="isBlockedX"> 横の壁にぶつかったならtrue。 </param>
        /// <param name="isBlockedY"> 床か天井にぶつかったならtrue。 </param>
        /// <returns> 動かした後の中心。 </returns>
        public Vector2 Move(Vector2 center, Vector2 size, Vector2 delta, out bool isBlockedX, out bool isBlockedY)
        {
            // 角に引っかからないよう、横と縦を分けて動かす。
            center.x = MoveAxis(center, size, delta.x, isHorizontal: true, out isBlockedX);
            center.y = MoveAxis(center, size, delta.y, isHorizontal: false, out isBlockedY);
            return center;
        }

        /// <summary> 1つの軸だけを動かす。 </summary>
        /// <param name="center"> 動かす前の中心。 </param>
        /// <param name="size"> 四角形の大きさ。 </param>
        /// <param name="delta"> 動かす量。 </param>
        /// <param name="isHorizontal"> 横に動かすならtrue。 </param>
        /// <param name="isBlocked"> ぶつかったならtrue。 </param>
        /// <returns> 動かした後の、その軸の座標。 </returns>
        private float MoveAxis(Vector2 center, Vector2 size, float delta, bool isHorizontal, out bool isBlocked)
        {
            isBlocked = false;
            float along = (isHorizontal ? center.x : center.y) + delta;
            if (delta == 0f) { return along; }

            float halfAlong = (isHorizontal ? size.x : size.y) * 0.5f;
            float across = isHorizontal ? center.y : center.x;
            float halfAcross = (isHorizontal ? size.y : size.x) * 0.5f;

            int edge = Mathf.FloorToInt(delta > 0f ? along + halfAlong - SKIN : along - halfAlong + SKIN);
            int first = Mathf.FloorToInt(across - halfAcross + SKIN);
            int last = Mathf.FloorToInt(across + halfAcross - SKIN);

            for (int i = first; i <= last; i++)
            {
                if (!(isHorizontal ? IsSolid(edge, i) : IsSolid(i, edge))) { continue; }

                isBlocked = true;
                return delta > 0f ? edge - halfAlong : edge + 1 + halfAlong;
            }

            return along;
        }
    }
}
