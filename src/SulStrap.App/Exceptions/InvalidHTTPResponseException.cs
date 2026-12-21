using System;

namespace SulStrap.Exceptions;

internal sealed class InvalidHTTPResponseException(string message) : Exception(message)
{
}
