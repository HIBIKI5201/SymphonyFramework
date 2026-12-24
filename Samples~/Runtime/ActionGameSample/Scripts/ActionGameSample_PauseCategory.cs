using SymphonyFramework.FermataModule;

namespace SymphonyFramework.Samples.ActionGameSample
{
    /// <summary>
    ///     ゲームプレイのポーズカテゴリー。
    /// </summary>
    /// <remarks> このカテゴリーだけを止めるため、ポーズ画面と画面の暗転は動き続ける。 </remarks>
    public interface IActionGameSample_Gameplay : IPausable { }
}
