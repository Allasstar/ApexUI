namespace ApexUI.Core;

/// The system's Back button or gesture. Set Handled when the app went back a step itself;
/// otherwise the platform leaves the app.
public sealed class BackEventArgs
{
    public bool Handled { get; set; }
}
