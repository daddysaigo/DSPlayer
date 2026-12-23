namespace DSPlayer.Services.Bbs;

public sealed class BbsPost
{
    private string? _posterId;
    private bool _posterIdParsed;

    public int Number { get; init; }
    public string Name { get; init; } = "";
    public string Mail { get; init; } = "";
    public string DateId { get; init; } = "";
    public string BodyHtml { get; init; } = "";
    public string BodyText { get; init; } = "";
    public string? Title { get; init; }

    /// <summary>2ch / したらば poster ID, or null when the board has none.</summary>
    public string? PosterId
    {
        get
        {
            // Read for every post on each update; parse the header once.
            if (!_posterIdParsed)
            {
                _posterId = BbsPosterId.Extract(DateId);
                _posterIdParsed = true;
            }
            return _posterId;
        }
    }

    public string DisplayHeader =>
        $"{Number} ：{Name}：{DateId}";
}
