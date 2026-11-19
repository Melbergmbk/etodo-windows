namespace Etodo.Core.Tests;

public class AppIdentityTests
{
    [Fact]
    public void AppIdentityIsEtodo()
    {
        Assert.Equal("Etodo", AppIdentity.DisplayName);
        Assert.Equal("Etodo", AppIdentity.FolderName);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Assert.Equal(Path.Combine(local, "Etodo"), AppIdentity.SupportFolder);
    }
}
