using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using TheBuilder.BlurPlaceholder.Generation;
using TheBuilder.BlurPlaceholder.Media;
using TheBuilder.BlurPlaceholder.Models;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Services;

namespace TheBuilder.BlurPlaceholder.Tests;

public sealed class MediaPlaceholderProcessorTests
{
    private const string MediaPath = "/media/image.jpg";

    [Theory]
    [MemberData(nameof(StorageFailures))]
    public async Task A_storage_failure_clears_the_placeholder_for_a_retry_instead_of_failing_the_save(Exception failure)
    {
        var media = CreateImage();

        var result = await CreateProcessor(failure).GenerateAsync(media, CancellationToken.None);

        Assert.Equal(PlaceholderGenerationStatus.RetryableFailure, result.Status);
        media.Received(1).SetValue(Constants.PropertyAlias, string.Empty);
    }

    [Fact]
    public async Task A_generated_placeholder_is_stored()
    {
        var media = CreateImage();

        await CreateProcessor(PlaceholderGenerationResult.Generated("thumbhash:abc")).GenerateAsync(media, CancellationToken.None);

        media.Received(1).SetValue(Constants.PropertyAlias, "thumbhash:abc");
    }

    [Fact]
    public async Task An_unsupported_image_loses_the_placeholder_of_the_file_it_replaced()
    {
        var media = CreateImage();

        await CreateProcessor(PlaceholderGenerationResult.Unsupported("not an image")).GenerateAsync(media, CancellationToken.None);

        media.Received(1).SetValue(Constants.PropertyAlias, string.Empty);
    }

    [Fact]
    public async Task A_placeholder_stays_while_generation_is_turned_off()
    {
        var media = CreateImage();

        await CreateProcessor(PlaceholderGenerationResult.Disabled).GenerateAsync(media, CancellationToken.None);

        media.DidNotReceive().SetValue(Constants.PropertyAlias, Arg.Any<object?>());
    }

    [Fact]
    public async Task A_cancelled_run_is_not_reported_as_a_failed_image()
    {
        var media = CreateImage();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            CreateProcessor(new OperationCanceledException()).GenerateAsync(media, cancellation.Token));

        media.DidNotReceive().SetValue(Constants.PropertyAlias, Arg.Any<object?>());
    }

    public static TheoryData<Exception> StorageFailures() =>
    [
        new IOException("locked"),
        // Blob storage providers have their own exception types, and their timeouts are cancellations.
        new BlobStorageException(),
        new TaskCanceledException("timed out"),
    ];

    private static MediaPlaceholderProcessor CreateProcessor(Exception failure)
    {
        var mediaService = Substitute.For<IMediaService>();
        mediaService.GetMediaFileContentStream(MediaPath).Throws(failure);
        return CreateProcessor(mediaService, Substitute.For<IPlaceholderGenerator>());
    }

    private static MediaPlaceholderProcessor CreateProcessor(PlaceholderGenerationResult result)
    {
        var mediaService = Substitute.For<IMediaService>();
        mediaService.GetMediaFileContentStream(MediaPath).Returns(_ => new MemoryStream([1]));
        var generator = Substitute.For<IPlaceholderGenerator>();
        generator.GenerateAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>()).Returns(result);
        return CreateProcessor(mediaService, generator);
    }

    private static MediaPlaceholderProcessor CreateProcessor(IMediaService mediaService, IPlaceholderGenerator generator)
    {
        var urlGenerator = Substitute.For<IMediaUrlGenerator>();
        urlGenerator.TryGetMediaPath(Arg.Any<string?>(), Arg.Any<object?>(), out Arg.Any<string?>())
            .Returns(call =>
            {
                call[2] = MediaPath;
                return true;
            });

        return new MediaPlaceholderProcessor(
            generator,
            mediaService,
            new MediaUrlGeneratorCollection(() => [urlGenerator]),
            Substitute.For<ILogger<MediaPlaceholderProcessor>>());
    }

    private static IMedia CreateImage()
    {
        var source = Substitute.For<IProperty>();
        source.GetValue().Returns(MediaPath);
        var properties = Substitute.For<IPropertyCollection>();
        properties.TryGetValue(Constants.SourcePropertyAlias, out Arg.Any<IProperty?>())
            .Returns(call =>
            {
                call[1] = source;
                return true;
            });
        var media = Substitute.For<IMedia>();
        media.Properties.Returns(properties);
        return media;
    }

    private sealed class BlobStorageException : Exception;
}
