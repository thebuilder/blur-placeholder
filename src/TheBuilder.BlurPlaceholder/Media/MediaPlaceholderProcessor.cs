using Microsoft.Extensions.Logging;
using TheBuilder.BlurPlaceholder.Generation;
using TheBuilder.BlurPlaceholder.Models;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Services;
using Umbraco.Extensions;

namespace TheBuilder.BlurPlaceholder.Media;

internal sealed class MediaPlaceholderProcessor(
    IPlaceholderGenerator generator,
    IMediaService mediaService,
    MediaUrlGeneratorCollection mediaUrlGenerators,
    ILogger<MediaPlaceholderProcessor> logger) : IMediaPlaceholderProcessor
{
    public async Task<PlaceholderGenerationResult> GenerateAsync(
        IMedia media,
        CancellationToken cancellationToken = default)
    {
        if (!media.TryGetMediaPath(Constants.SourcePropertyAlias, mediaUrlGenerators, out string? mediaPath)
            || string.IsNullOrWhiteSpace(mediaPath))
        {
            var unsupported = PlaceholderGenerationResult.Unsupported("The image file path could not be resolved.");
            Apply(media, unsupported);
            return unsupported;
        }

        try
        {
            using Stream source = mediaService.GetMediaFileContentStream(mediaPath);
            var result = await generator.GenerateAsync(source, cancellationToken);
            Apply(media, result);
            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // Storage providers throw their own exception types, and a placeholder must never fail the
            // media save. Clearing the value is what makes maintenance retry the image.
            logger.LogWarning(exception, "Could not generate a placeholder for image media {MediaKey} at {MediaPath}", media.Key, mediaPath);
            var failure = PlaceholderGenerationResult.RetryableFailure(exception.Message);
            Apply(media, failure);
            return failure;
        }
    }

    private static void Apply(IMedia media, PlaceholderGenerationResult result)
    {
        switch (result.Mutation.Kind)
        {
            case PlaceholderMutationKind.Keep:
                return;
            case PlaceholderMutationKind.Clear:
                media.SetValue(Constants.PropertyAlias, string.Empty);
                return;
            case PlaceholderMutationKind.Set:
                media.SetValue(Constants.PropertyAlias, result.Mutation.Value);
                return;
            default:
                throw new InvalidOperationException($"Unsupported placeholder mutation {result.Mutation.Kind}.");
        }
    }
}
