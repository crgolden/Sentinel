namespace Sentinel.Components.Shared;

public static class Styles
{
    public const string Page = "w-full max-w-[1100px] mx-auto px-4 pt-7 pb-14";

    public const string Column = "grid gap-7 min-w-0 w-full max-w-[760px] mx-auto";

    public const string Stack = "grid gap-5 min-w-0";

    public const string Body = "grid gap-3 min-w-0";

    public const string Strong = "font-semibold wrap-anywhere";

    public const string Muted = "m-0 text-[0.82rem] text-muted wrap-anywhere";

    public const string CrashNotice = "bg-surface text-critical border-b border-critical px-4 py-3 [body:has(#connection-notice)_&]:hidden!";

    public const string Connected = Stack + " in-data-dropped:[&_button]:opacity-55 in-data-dropped:[&_button]:cursor-default";

    public const string ConnectionBadge = Floating + " starting:opacity-0";

    public const string DroppedBadge = Floating + " hidden in-data-dropped:block in-data-dropped:starting:opacity-0";

    public const string Floating = "fixed bottom-4 right-4 z-20 m-0 max-w-[36ch] bg-surface border border-rule border-l-4 border-l-wait rounded-md px-3.5 py-2.5 text-[0.85rem] text-ink-2 shadow-sm transition-opacity delay-1000";

    public const string FloatingNotice = Notice + " sticky top-2 z-10 shadow-sm";

    public const string Header = "grid gap-1.5";

    public const string Section = "grid gap-3.5 min-w-0";

    public const string Fold = "grid gap-3.5 min-w-0 [&[open]>summary]:mb-3.5";

    public const string Lede = "text-ink-2 m-0 max-w-[65ch]";

    public const string Label = "text-[0.72rem] uppercase tracking-[0.08em] text-muted font-semibold";

    public const string Panel = "bg-surface border border-rule rounded-md px-[18px] py-4 grid gap-3 min-w-0";

    public const string Card = "bg-surface border border-rule border-l-4 rounded-md px-[18px] py-4 grid gap-3 min-w-0";

    public const string CardWaiting = Card + " border-l-wait";

    public const string CardSettled = Card + " border-l-done";

    public const string CardHead = "flex flex-wrap gap-2 items-start justify-between";

    public const string CardTitle = "text-[1.05rem] font-semibold m-0 text-balance wrap-anywhere";

    public const string Block = "grid gap-1";

    public const string Text = "m-0 text-ink-2 whitespace-pre-wrap wrap-anywhere max-w-[68ch]";

    public const string Plain = "m-0 wrap-anywhere";

    public const string Meta = "m-0 flex flex-wrap gap-x-3.5 gap-y-1 text-[0.82rem] text-muted";

    public const string Mono = "font-mono text-[0.85em] wrap-anywhere";

    public const string Primary = "bg-accent border-accent text-accent-ink font-semibold";

    public const string Dangerous = "border-critical text-critical";

    public const string Row = "flex flex-wrap gap-2 items-center";

    public const string Status = "m-0 text-[0.85rem] text-ink-2";

    public const string Warn = "m-0 text-wait font-semibold";

    public const string Critical = "m-0 text-[0.82rem] text-critical wrap-anywhere";

    public const string Answer = "bg-bg rounded-[5px] px-2.5 py-2 m-0 whitespace-pre-wrap wrap-anywhere";

    public const string Quote = "m-0 text-[1.05rem] font-medium whitespace-pre-wrap wrap-anywhere border-l-[3px] border-l-accent pl-3";

    public const string Message = "m-0 bg-bg rounded-[5px] px-3 py-2.5 font-mono text-[0.85rem] leading-normal whitespace-pre-wrap wrap-anywhere";

    public const string Rows = "list-none m-0 p-0 grid border border-rule rounded-md bg-surface";

    public const string RowEntry = "grid gap-1.5 px-3.5 py-2.5 border-b border-rule last:border-b-0 min-w-0";

    public const string NumberedEntry = "grid grid-cols-[2.2rem_minmax(0,1fr)] gap-x-2.5 gap-y-0.5 px-3.5 py-2.5 border-b border-rule last:border-b-0";

    public const string EntryNumber = "tabular-nums text-muted text-[0.85rem] pt-px";

    public const string EntryEvidence = "col-start-2 m-0 text-[0.82rem] text-ink-2 wrap-anywhere font-mono";

    public const string EntryTime = "col-start-2 text-[0.78rem] text-muted";

    public const string Bullets = "list-disc m-0 pl-5 grid gap-1 text-[0.88rem] text-ink-2 wrap-anywhere";

    public const string EmptyState = "text-ink-2 m-0 bg-surface border border-dashed border-rule rounded-md px-[18px] py-4";

    public const string Notice = "m-0 bg-surface border border-rule border-l-4 border-l-info rounded-md px-[18px] py-3";

    public const string Badge = "inline-block px-2 py-px rounded-full text-xs font-bold border border-current whitespace-nowrap";

    public const string TranscriptEntry = "grid gap-1.5 px-3.5 py-2.5 border-b border-rule last:border-b-0 border-l-4 min-w-0";

    public const string Spoken = "m-0 whitespace-pre-wrap wrap-anywhere";

    public const string Frame = "w-full h-screen border border-rule rounded-md bg-surface";

    public const string TableFrame = "overflow-x-auto border border-rule rounded-md bg-surface";

    public const string Tiles = "grid gap-3.5 grid-cols-[repeat(auto-fit,minmax(min(100%,320px),1fr))]";

    public const string Split = "grid gap-7 lg:grid-cols-[minmax(0,7fr)_minmax(0,5fr)]";

    public const string ButtonLink = "inline-block rounded-[5px] px-3 py-1.5 text-[0.9rem] no-underline border border-rule bg-bg text-ink";

    public const string NavBar = "bg-surface border-b border-rule";

    public const string NavRow = "w-full max-w-[1100px] mx-auto px-4 py-2.5 flex flex-wrap gap-x-4 gap-y-2 items-center";

    public const string NavBrand = "font-bold text-ink no-underline";

    public const string NavLinks = "list-none m-0 p-0 mr-auto flex flex-wrap gap-x-3.5 gap-y-1 text-[0.9rem]";

    public const string NavLink = "text-ink-2 no-underline aria-[current=page]:text-accent aria-[current=page]:font-semibold";
}
