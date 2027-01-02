namespace ApexUI.Core;

public enum TouchPhase { Began, Moved, Ended, Cancelled }

/// What a pointer event came from. A finger has no hover and covers what it touches.
public enum PointerKind { Mouse, Touch }

[Flags]
public enum Axes
{
    None       = 0,
    Horizontal = 1,
    Vertical   = 2,
    Both       = Horizontal | Vertical,
}

/// A widget whose content a finger drags. UiHost finds the nearest one that can move in the finger's direction,
/// and keeps it moving after a quick release.
public interface ITouchScrollable
{
    /// Whether the content is longer than the view along axis (Horizontal or Vertical).
    bool CanScroll(Axes axis);

    /// Moves the content with the finger, in this widget's layout units. Returns false when nothing moved.
    bool ScrollByTouch(float dx, float dy);
}

/// A widget that two fingers zoom.
public interface ITouchZoomable
{
    /// (x, y): the point between the fingers, in this widget's layout space; (dx, dy): how far it moved.
    void ZoomByTouch(float x, float y, float factor, float dx, float dy);
}
