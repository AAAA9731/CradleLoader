using CradleLoader.Localization;

namespace CradleLoader.Save
{
    /// <summary>Notice strings for mod save data. See <see cref="BuiltinTexts"/> for the pattern; <c>{0}</c> is the list of mod names.</summary>
    internal static class SaveStrings
    {
        internal const string Reset = "&&cl_save_reset";
        internal const string WriteFailed = "&&cl_save_write_failed";

        internal static void Register(LocalizationAPI loc)
        {
            loc.Register(Reset, "Mod save data could not be read and was reset: {0}",
                zh: "模组存档数据读取失败，已恢复为初始值：{0}",
                zhTc: "模組存檔資料讀取失敗，已恢復為初始值：{0}",
                ja: "MODのセーブデータを読み込めなかったため、初期状態に戻しました：{0}");

            loc.Register(WriteFailed, "Mod save data could not be saved: {0}",
                zh: "模组存档数据保存失败：{0}",
                zhTc: "模組存檔資料儲存失敗：{0}",
                ja: "MODのセーブデータを保存できませんでした：{0}");
        }
    }
}
