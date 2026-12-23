using System.Text.RegularExpressions;

namespace DSPlayer.Services.Bbs;

/// <summary>
/// PCRPlayer.xml &lt;board&gt;&lt;url&gt; rewrite rules (enabled defaults).
/// </summary>
public static partial class BbsUrlRewriter
{
    private static readonly (Regex Pattern, string Replacement)[] Rules =
    {
        // したらば旧ドメイン
        (LivedoorHost(),
            "jbbs.shitaraba.net/"),
        // Lite 版アドレス
        (LitePath(),
            "jbbs.shitaraba.net/bbs/"),
        // subject.cgi → 板トップ
        (SubjectCgi(),
            "jbbs.shitaraba.net/"),
    };

    [GeneratedRegex(@"jbbs\.livedoor\.jp/", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LivedoorHost();

    [GeneratedRegex(@"jbbs\.shitaraba\.net/bbs/lite/", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LitePath();

    [GeneratedRegex(@"jbbs\.shitaraba\.net/bbs/subject\.cgi/", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SubjectCgi();

    public static string Rewrite(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return url ?? "";

        var s = url.Trim();
        foreach (var (pattern, replacement) in Rules)
            s = pattern.Replace(s, replacement);
        return s;
    }
}
