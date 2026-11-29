namespace Booky.Api.Auth;

public static class BookyRoles
{
    public const string Viewer = "Viewer";
    public const string SuperUser = "SuperUser";
    public const string CatalogReaders = Viewer + "," + SuperUser;
}
