using System.ComponentModel;
using System.Runtime.CompilerServices;
using DSPlayer.Services.Bbs;

namespace DSPlayer.Models;

/// <summary>Everything the header line shows. One immutable value, so one change means one redraw.</summary>
public sealed record CommentHeader(
    int Number,
    string? NameText,
    string? DateId,
    string? PosterId,
    int IdCount,
    bool ShowNumber,
    bool ShowName,
    bool ShowDate);

/// <summary>UI row for one BBS post (supports new-post highlight + formatted header).</summary>
public sealed class CommentItem : INotifyPropertyChanged
{
    private bool _isNew;
    private CommentHeader _header;
    private bool _showResBadge;

    public CommentItem(BbsPost post, AppSettings settings, bool isNew = false)
    {
        Post = post ?? throw new ArgumentNullException(nameof(post));
        if (isNew)
        {
            _isNew = true;
            HighlightUntilUtc = DateTime.UtcNow.AddSeconds(8);
        }
        _header = new CommentHeader(post.Number, post.Name, post.DateId, post.PosterId, 0, true, true, true);
        RefreshHeader(settings);
    }

    public BbsPost Post { get; }

    public int Number => Post.Number;
    public string BodyText => Post.BodyText;
    public string NameText => Post.Name;
    public string DateId => Post.DateId;
    public string? PosterId => Post.PosterId;

    /// <summary>Plain-text header, used when copying comments.</summary>
    public string DisplayHeader { get; private set; } = "";

    public CommentHeader Header
    {
        get => _header;
        private set
        {
            if (_header == value) return;
            _header = value;
            OnPropertyChanged();
        }
    }

    public bool ShowResBadge
    {
        get => _showResBadge;
        private set
        {
            if (_showResBadge == value) return;
            _showResBadge = value;
            OnPropertyChanged();
        }
    }

    public int IdCount
    {
        get => _header.IdCount;
        set
        {
            if (_header.IdCount != value)
                Header = _header with { IdCount = value };
        }
    }

    public DateTime HighlightUntilUtc { get; private set; }

    public bool IsNew
    {
        get => _isNew;
        set
        {
            if (_isNew == value) return;
            _isNew = value;
            HighlightUntilUtc = value
                ? DateTime.UtcNow.AddSeconds(8)
                : DateTime.MinValue;
            OnPropertyChanged();
        }
    }

    public void RefreshHeader(AppSettings settings)
    {
        DisplayHeader = settings.FormatResHeader(Post, includeNumber: true);
        ShowResBadge = settings.ShowResNumber;
        Header = _header with
        {
            ShowNumber = settings.ShowResNumber,
            ShowName = settings.ShowResName,
            ShowDate = settings.ShowResDate,
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
