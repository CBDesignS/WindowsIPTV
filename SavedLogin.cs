using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

internal sealed class SavedLogin
{
    private static readonly byte[] Purpose = Encoding.UTF8.GetBytes("WindowsIPTV saved login v1");

    public string Name { get; set; }
    public string Server { get; set; }
    public string Username { get; set; }
    public string Password { get; set; }
    public List<int> FavouriteChannelIds { get; set; }
    public List<int> FavouriteSeriesIds { get; set; }

    public override string ToString()
    {
        return String.IsNullOrWhiteSpace(Name) ? new Uri(Server).Authority + " (" + Username + ")" : Name;
    }

    public bool Matches(SavedLogin other)
    {
        return new Uri(Server.TrimEnd('/') + "/").Equals(new Uri(other.Server.TrimEnd('/') + "/")) &&
            String.Equals(Username, other.Username, StringComparison.Ordinal);
    }

    public static List<SavedLogin> Load(string path)
    {
        try
        {
            var encrypted = File.ReadAllBytes(path);
            var bytes = ProtectedData.Unprotect(encrypted, Purpose, DataProtectionScope.CurrentUser);
            var json = Encoding.UTF8.GetString(bytes);
            var serializer = new JavaScriptSerializer();
            var profiles = json.TrimStart().StartsWith("[", StringComparison.Ordinal)
                ? serializer.Deserialize<List<SavedLogin>>(json)
                : new List<SavedLogin> { serializer.Deserialize<SavedLogin>(json) };
            profiles.RemoveAll(profile => profile == null || !Uri.IsWellFormedUriString(profile.Server, UriKind.Absolute)
                || String.IsNullOrEmpty(profile.Username) || String.IsNullOrEmpty(profile.Password));
            return profiles;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (CryptographicException) { }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
        return new List<SavedLogin>();
    }

    public static bool TrySave(string path, List<SavedLogin> profiles)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var bytes = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(profiles));
            var encrypted = ProtectedData.Protect(bytes, Purpose, DataProtectionScope.CurrentUser);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(temporary, encrypted);
            if (File.Exists(path))
                File.Replace(temporary, path, null);
            else
                File.Move(temporary, path);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        catch (CryptographicException) { return false; }
        finally
        {
            try { File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
