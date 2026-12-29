namespace NotMyBag.Rules.Tests;

internal static class RepoFiles
{
    public static string Path(string relative)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(System.IO.Path.Combine(dir.FullName, "NotMyBag.slnx")))
                return System.IO.Path.Combine(dir.FullName, relative);
        throw new DirectoryNotFoundException("NotMyBag.slnx not found above the test folder.");
    }
}
