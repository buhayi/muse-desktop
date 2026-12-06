using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MuseDesktop
{
    internal sealed class AccountProfile
    {
        internal static readonly AccountProfile Default = new AccountProfile("default", "默认账号");

        internal AccountProfile(string id, string name)
        {
            Id = id;
            Name = name;
        }

        internal string Id { get; }
        internal string Name { get; }

        // Leaving the name unset keeps the WebView2 profile used by previous versions.
        internal string WebViewProfileName => Id == Default.Id ? null : Id;
    }

    internal sealed class AccountStore
    {
        private const string ProfilePrefix = "muse-";
        internal const int MaxNameLength = 32;
        private readonly string directory;
        private readonly string selectionPath;

        internal AccountStore(string profileRoot)
        {
            directory = Path.Combine(profileRoot, "MuseAccounts");
            selectionPath = Path.Combine(directory, "active.txt");
        }

        internal IReadOnlyList<AccountProfile> List()
        {
            var profiles = new List<AccountProfile> { AccountProfile.Default };
            if (!Directory.Exists(directory)) return profiles;

            var named = Directory.EnumerateFiles(directory, ProfilePrefix + "*.txt")
                .Select(path => ReadProfile(Path.GetFileNameWithoutExtension(path)))
                .Where(profile => profile != null)
                .OrderBy(profile => profile.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(profile => profile.Id, StringComparer.Ordinal);
            profiles.AddRange(named);
            return profiles;
        }

        internal AccountProfile LoadActive()
        {
            var id = ReadIfPresent(selectionPath)?.Trim();
            return ReadProfile(id) ?? AccountProfile.Default;
        }

        internal AccountProfile Add(string name)
        {
            name = name?.Trim();
            if (!IsValidName(name) || List().Any(p => StringComparer.OrdinalIgnoreCase.Equals(p.Name, name)))
                throw new ArgumentException("请输入不同于现有账号的名称（1–32 个字符）。", nameof(name));

            var profile = new AccountProfile(ProfilePrefix + Guid.NewGuid().ToString("N"), name);
            WriteAtomic(Path.Combine(directory, profile.Id + ".txt"), profile.Name, replace: false);
            return profile;
        }

        internal void SaveActive(AccountProfile account)
        {
            if (ReadProfile(account.Id) == null) throw new IOException("找不到要切换的账号。");
            WriteAtomic(selectionPath, account.Id, replace: true);
        }

        internal static bool IsValidName(string name)
        {
            return !string.IsNullOrWhiteSpace(name) && name.Length <= MaxNameLength && !name.Any(char.IsControl);
        }

        private AccountProfile ReadProfile(string id)
        {
            if (id == AccountProfile.Default.Id) return AccountProfile.Default;
            if (id == null || !id.StartsWith(ProfilePrefix, StringComparison.Ordinal) ||
                !Guid.TryParseExact(id.Substring(ProfilePrefix.Length), "N", out var guid) ||
                id != ProfilePrefix + guid.ToString("N")) return null;

            var name = ReadIfPresent(Path.Combine(directory, id + ".txt"))?.Trim();
            return IsValidName(name) ? new AccountProfile(id, name) : null;
        }

        private static string ReadIfPresent(string path)
        {
            try { return File.ReadAllText(path); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        private void WriteAtomic(string path, string value, bool replace)
        {
            Directory.CreateDirectory(directory);
            var temporary = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(temporary, value);
                // Each alias has its own file so adding an account doesn't rewrite the others.
                try { File.Move(temporary, path); }
                catch (IOException) when (replace && File.Exists(path)) { File.Replace(temporary, path, null); }
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
    }
}
