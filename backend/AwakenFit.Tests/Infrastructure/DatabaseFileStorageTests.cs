using AwakenFit.Infrastructure.Files;
using AwakenFit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AwakenFit.Tests.Infrastructure;

public class DatabaseFileStorageTests
{
    private static DatabaseFileStorage Create()
    {
        var name = "files-" + Guid.NewGuid();
        var sp = new ServiceCollection().AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(name)).BuildServiceProvider();
        return new DatabaseFileStorage(sp.GetRequiredService<IServiceScopeFactory>());
    }

    [Fact]
    public async Task Saves_overwrites_reads_and_deletes()
    {
        var storage = Create();
        Assert.Null(await storage.OpenReadAsync("photos/a.jpg"));

        await storage.SaveAsync("photos/a.jpg", [1, 2, 3]);
        await storage.SaveAsync("photos/a.jpg", [4, 5]);
        await using (var s = await storage.OpenReadAsync("photos/a.jpg"))
        {
            using var ms = new MemoryStream();
            await s!.CopyToAsync(ms);
            Assert.Equal(new byte[] { 4, 5 }, ms.ToArray());
        }

        await storage.DeleteAsync("photos/a.jpg");
        await storage.DeleteAsync("photos/a.jpg");
        Assert.Null(await storage.OpenReadAsync("photos/a.jpg"));
    }

    [Theory]
    [InlineData("../etc/passwd")]
    [InlineData("/abs/path")]
    [InlineData("")]
    public async Task Rejects_unsafe_paths(string path)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Create().SaveAsync(path, [1]));
    }
}
