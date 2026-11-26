namespace BuildingBlocks.Exceptions;

// 409: the request was valid, but the server's state no longer matches what the client assumed
public class ConflictException : Exception
{
    public ConflictException(string message) : base(message) { }
}
