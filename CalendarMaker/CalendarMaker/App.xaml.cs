using System.Windows;
using QuestPDF.Infrastructure;

namespace CalendarMaker
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // QuestPDF のライセンス。商用条件に合わせて切り替えること。
            QuestPDF.Settings.License = LicenseType.Community;

            // PDF 出力は別スレッドでページを描画する。共有スタイルを先に Seal して
            // UI スレッド以外からも使える状態にしておく。
            foreach (var value in Resources.Values)
            {
                if (value is Style style && !style.IsSealed) style.Seal();
            }
        }
    }
}
