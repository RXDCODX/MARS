namespace MARS.Tekken.Application.Ports;

public interface ITekkenSessionProtector
{
    string Protect(string value);

    string? Unprotect(string protectedValue);
}
