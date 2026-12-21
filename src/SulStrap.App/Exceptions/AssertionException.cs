using System;

namespace SulStrap.Exceptions;

internal sealed class AssertionException(string message)
    : Exception(message + "\n\nThis is very likely just an off-chance error. Please report this first, and then start SulStrap again.")
{ }
