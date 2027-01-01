using PrerollPlus.Core;

namespace PrerollPlus.Tests;

/// <summary>A few titles for tests without Jellyfin.</summary>
internal static class Library
{
    public static readonly Title Batman = new()
    {
        Id = "1", Name = "The Batman", Year = 2022, Genres = ["Crime", "Thriller"], Studios = ["DC Films"], Tags = ["superhero"],
        Franchise = "The Batman Collection", FranchiseTmdb = 948485, Ids = Ids("tmdb", "414906")
    };

    public static readonly Title Insidious = new()
    {
        Id = "2", Name = "Insidious", Year = 2010, Genres = ["Horror", "Thriller"], Studios = ["Blumhouse Productions"], Tags = ["Horror"],
        Ids = Ids("tmdb", "49018")
    };

    public static readonly Title BreakfastClub = new() { Id = "3", Name = "The Breakfast Club", Year = 1985, Genres = ["Comedy"], Ids = Ids("tmdb", "2108") };

    public static readonly Title HobbsAndShaw = new()
    {
        Id = "4", Name = "Fast & Furious Presents: Hobbs & Shaw", Genres = ["Action"],
        Franchise = "The Fast and the Furious", FranchiseTmdb = 9485, Ids = Ids("tmdb", "384018")
    };

    public static readonly Title FastFive = new()
    {
        Id = "5", Name = "Fast Five", Genres = ["Action"], Franchise = "The Fast and the Furious", FranchiseTmdb = 9485, Ids = Ids("tmdb", "51497")
    };

    public static readonly Title StrangerThings = new() { Id = "6", Name = "Stranger Things", Series = true, Genres = ["Horror"], Ids = Ids("tmdb", "66732") };

    public static readonly Title HomeVideo = new() { Id = "7", Name = "Our Holiday" };

    public static readonly Title[] All = [Batman, Insidious, BreakfastClub, HobbsAndShaw, FastFive, StrangerThings, HomeVideo];

    public static Dictionary<string, string> Ids(string provider, string id) => new() { [provider] = id };

    public static ClipRules Clip(params TitleRule[] match) => new() { Titles = new() { Match = match } };

    public static ClipRules Clip(params DateRule[] dates) => new() { Dates = dates };
}
