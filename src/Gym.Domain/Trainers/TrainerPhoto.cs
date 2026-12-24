namespace Gym.Domain.Trainers;

/// <summary>
/// A trainer's one photo (BUSINESS_RULES.md §15 <i>A trainer's card</i>): what the page needs to lay it
/// out before it loads. The bytes live on the files volume in two files, the photo and a small copy
/// for lists, under names made from <see cref="Id"/>.
/// </summary>
/// <remarks>
/// A new photo gets a new id, so an id never has other bytes and a browser may keep a photo for good.
/// </remarks>
/// <param name="Width">The stored (large) photo's width in pixels.</param>
/// <param name="Height">The stored (large) photo's height in pixels.</param>
public sealed record TrainerPhoto(Guid Id, int Width, int Height)
{
    public const string Large = "large";

    public const string Small = "small";

    /// <summary>The file store's key of the photo, at most 1600 pixels on its long side.</summary>
    public string LargeKey => KeyOf(Id, Large);

    /// <summary>The file store's key of the small copy for lists, 480 pixels.</summary>
    public string SmallKey => KeyOf(Id, Small);

    public static string KeyOf(Guid photoId, string size) => $"trainers/{photoId:N}-{size}.webp";
}
