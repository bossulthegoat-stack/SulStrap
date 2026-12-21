using System;
using System.Net;

namespace SulStrap.Exceptions;

public class InvalidChannelException(HttpStatusCode? statusCode) : Exception
{
    public HttpStatusCode? StatusCode = statusCode;
}
