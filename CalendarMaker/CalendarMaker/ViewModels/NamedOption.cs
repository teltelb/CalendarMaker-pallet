namespace CalendarMaker.ViewModels
{
    /// <summary>コンボボックスの選択肢（値と表示名）。</summary>
    public sealed record NamedOption<T>(T Value, string Label)
    {
        public override string ToString() => Label;
    }
}
