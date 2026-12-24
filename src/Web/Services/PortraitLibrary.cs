using Praetoria.Core.Presentation;

namespace Praetoria.Web.Services;

/// <summary>The faces (docs/ART_DIRECTION.md, "People in parts"; made by tools/art/heads), as the client loads them. The book of faces, the
/// rules of who wears which and how everybody looks are in Core (<see cref="FaceBook"/>, <see cref="FaceCast"/>, <see cref="Looks"/>),
/// where the tests read them.</summary>
public sealed class PortraitLibrary
{
    public FaceBook Book { get; }
    private PortraitLibrary(FaceBook book) => Book = book;
    public int Count => Book.Count;
    public static PortraitLibrary Parse(string peopleJson) => new(FaceBook.Parse(peopleJson));
}
