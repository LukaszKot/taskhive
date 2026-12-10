using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Images;

namespace TaskHive.IntegrationTests;

internal static class SharedApiImage
{
    private static readonly IFutureDockerImage Image = new ImageFromDockerfileBuilder()
        .WithDockerfileDirectory(CommonDirectoryPath.GetGitDirectory(), string.Empty)
        .WithDockerfile("src/Hosts/TaskHive.Api/Dockerfile")
        .Build();

    private static readonly Lazy<Task> Created = new(() => Image.CreateAsync());

    public static async Task<IFutureDockerImage> GetAsync()
    {
        await Created.Value;

        return Image;
    }
}
