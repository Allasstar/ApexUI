using ApexUI.Layout;

namespace ApexUI.Widgets;

/// Tight vertical stack of related controls (e.g. X/Y coordinates or a checkbox group)
/// designed to sit in the control column of a PropertyRow.
public class PropertyStack : Column
{
    public PropertyStack(params Widget[] children) : base(children)
    {
        SpacingSource = t => t.SpacingXs;
    }
}
