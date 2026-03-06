namespace ParcelTracking.Application.Services.Helpers;

public static class TrackingNumberGenerator
{
    const string Prefix = "PKT";
    const string Characters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
    const int RandomLength = 12;

    public static string Generate() => Prefix + RandomString(RandomLength);

    static string RandomString(int length)
    {
        char[] chars = new char[length];
        for (int i = 0; i < length; i++)
        {
            chars[i] = Characters[Random.Shared.Next(Characters.Length)];
        }
        return new string(chars);
    }
}
