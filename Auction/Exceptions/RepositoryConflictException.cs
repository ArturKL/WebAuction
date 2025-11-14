namespace Auction.Exceptions;

public sealed class RepositoryConflictException : Exception
{
    public RepositoryConflictException(string message) : base(message) { }
}