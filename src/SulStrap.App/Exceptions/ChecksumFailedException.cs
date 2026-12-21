using System;

namespace SulStrap.Exceptions;

internal sealed class ChecksumFailedException(string message) : Exception(message)
{
}
