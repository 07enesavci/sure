using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace Sure.Native
{
    /// <summary>Windows açılışında başlama. Yalnızca bu kullanıcının kayıt anahtarını kullanır.</summary>
    public sealed class Autostart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private readonly string _name, _command;

        public Autostart(string name, string exe) { _name = name; _command = "\"" + exe + "\" --gizli"; }

        public bool Enabled
        {
            get
            {
                try { using var key = Registry.CurrentUser.OpenSubKey(RunKey); return key?.GetValue(_name) is string; }
                catch (Exception e) when (Denied(e)) { return false; }
            }
        }

        public bool Set(bool on)
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKey);
                if (on) key.SetValue(_name, _command); else key.DeleteValue(_name, false);
                return true;
            }
            catch (Exception e) when (Denied(e)) { return false; }
        }

        /// <summary>Exe başka klasöre taşındıysa kaydı yeni yere çevirir.</summary>
        public void Repair()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
                if (key?.GetValue(_name) is string old && old != _command) key.SetValue(_name, _command);
            }
            catch (Exception e) when (Denied(e)) { }
        }

        private static bool Denied(Exception e) => e is SecurityException || e is UnauthorizedAccessException || e is IOException;
    }
}
