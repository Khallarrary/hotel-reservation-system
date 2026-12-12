namespace HotelApp.Application.Exceptions;

public sealed class QuartoIndisponivelException(string message) : ConflictException(message)
{
}
