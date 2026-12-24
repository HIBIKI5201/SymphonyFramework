using UnityEngine;

namespace SymphonyFramework.Samples.ActionGameSample
{
    /// <summary> 画面の大きさによらず、1280x720の座標で描くための補助。 </summary>
    public static class ActionGameSample_Gui
    {
        public const float WIDTH = 1280f;
        public const float HEIGHT = 720f;

        private static Matrix4x4 _previousMatrix;

        /// <summary> 縦横比を保ったまま、画面の中央に収まる座標へ切り替える。 </summary>
        public static void Begin()
        {
            _previousMatrix = GUI.matrix;
            float scale = Mathf.Min(Screen.width / WIDTH, Screen.height / HEIGHT);
            Vector3 offset = new((Screen.width - WIDTH * scale) * 0.5f, (Screen.height - HEIGHT * scale) * 0.5f, 0f);
            GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(scale, scale, 1f));
        }

        /// <summary> 座標を元へ戻す。 </summary>
        public static void End() => GUI.matrix = _previousMatrix;

        /// <summary> 背景の色に埋もれないよう、影を付けて文字を描く。 </summary>
        /// <param name="rect"> 描く範囲。 </param>
        /// <param name="text"> 文字。 </param>
        /// <param name="size"> 文字の大きさ。 </param>
        /// <param name="anchor"> 揃え方。 </param>
        public static void Label(Rect rect, string text, int size, TextAnchor anchor)
        {
            GUIStyle style = new(GUI.skin.label) { fontSize = size, alignment = anchor, wordWrap = true };
            Color previous = GUI.color;

            GUI.color = new Color(0f, 0f, 0f, 0.75f);
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, style);
            GUI.color = Color.white;
            GUI.Label(rect, text, style);

            GUI.color = previous;
        }

        /// <summary> 画面全体を黒く覆う。座標を切り替えていないときに呼ぶ。 </summary>
        /// <param name="alpha"> 黒さ（0から1）。 </param>
        public static void Cover(float alpha)
        {
            if (alpha <= 0f) { return; }

            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
