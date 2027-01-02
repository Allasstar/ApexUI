namespace ApexUI.Widgets;

public enum GraphPortDirection
{
    Input,
    Output,
}

public enum GraphPortShape
{
    Circle,
    Square,
    Diamond,
}

public sealed record GraphPortView(
    string Name,
    string Label,
    GraphPortDirection Direction,
    SKColor Color,
    string? TypeTag = null,
    GraphPortShape Shape = GraphPortShape.Circle,
    bool AllowMultiple = false,
    string? ValueHint = null,
    bool IsPinned = false);

public sealed class GraphNodeView
{
    public required int Id { get; init; }

    public required string Title { get; init; }

    public string? Subtitle { get; init; }

    public SKColor HeaderColor { get; init; }

    public float X { get; set; }

    public float Y { get; set; }

    public float Width { get; init; } = 176f;

    public float BodyHeight { get; init; }

    public bool IsCollapsed { get; set; }

    public bool IsMuted { get; set; }

    public bool HasError { get; set; }

    public bool IsPinned { get; set; }

    public IReadOnlyList<GraphPortView> Inputs { get; init; } = [];

    public IReadOnlyList<GraphPortView> Outputs { get; init; } = [];

    public object? Tag { get; init; }
}

public readonly record struct GraphLinkView(
    int Id,
    int FromNodeId,
    string FromPort,
    int ToNodeId,
    string ToPort,
    SKColor Color = default);

public sealed class GraphFrameView
{
    public required int Id { get; init; }

    public string Title { get; init; } = "";

    public float X { get; set; }

    public float Y { get; set; }

    public float Width { get; set; } = 320f;

    public float Height { get; set; } = 220f;

    public SKColor Color { get; init; }

    public bool AutoResize { get; init; }
}

public readonly record struct GraphPortRef(int NodeId, string PortName, GraphPortDirection Direction);

public readonly record struct GraphNodeMove(int NodeId, float FromX, float FromY, float ToX, float ToY);

public readonly record struct GraphFrameResize(int FrameId, float X, float Y, float Width, float Height);

public readonly record struct GraphLinkRequest(int FromNodeId, string FromPort, int ToNodeId, string ToPort);

public readonly record struct GraphCanvasDrop(
    GraphPortRef SourcePort,
    float GraphX,
    float GraphY,
    float WindowX,
    float WindowY);
