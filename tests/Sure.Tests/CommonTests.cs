using System;
using System.Collections.Generic;
using System.IO;
using Common;
using Xunit;

namespace Common.Tests
{
    public class StyleTests
    {
        /// <summary>Kaynaklar tembel yüklenir; hatalı stil ancak kullanılınca patlar. Hepsini burada yükle.</summary>
        [Fact]
        public void Butun_stiller_yuklenir()
        {
            var errors = "";
            var thread = new System.Threading.Thread(() =>
            {
                try
                {
                    var name = typeof(Theme).Assembly.GetName().Name;
                    if (System.Windows.Application.ResourceAssembly == null) System.Windows.Application.ResourceAssembly = typeof(Theme).Assembly;
                    var all = new System.Windows.ResourceDictionary { Source = new Uri("pack://application:,,,/" + name + ";component/common/styles.xaml") };
                    foreach (var key in all.Keys)
                        try { if (all[key] is System.Windows.Style style) style.Seal(); }
                        catch (Exception e) { errors += key + ": " + e.GetBaseException().Message + "\n"; }
                }
                catch (Exception e) { errors += e; }
            });
            thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.True(errors.Length == 0, errors);
        }
    }

    public sealed class SettingsStoreTests : IDisposable
    {
        public sealed class Sample
        {
            public int Number { get; set; } = 7;
            public string Text { get; set; } = "ilk";
            public Dictionary<string, int> Map { get; set; } = new Dictionary<string, int>();
        }

        private readonly string _folder = Path.Combine(Path.GetTempPath(), "ayar-test-" + Guid.NewGuid().ToString("N"));
        private SettingsStore<Sample> Store() => new SettingsStore<Sample>(_folder, "a.json");
        private string File1 => Path.Combine(_folder, "a.json");

        [Fact]
        public void Dosya_yokken_varsayilan_gelir() => Assert.Equal(7, Store().Load().Number);

        [Fact]
        public void Turkce_karakterler_korunur()
        {
            var value = new Sample { Number = 3, Text = "ğüşıöç İĞÜŞÖÇ \"tırnak\"" };
            value.Map["C:\\Oyun\\şahin.exe"] = 5;
            Assert.True(Store().Save(value));
            var back = Store().Load();
            Assert.Equal(value.Text, back.Text);
            Assert.Equal(5, back.Map["C:\\Oyun\\şahin.exe"]);
        }

        [Fact]
        public void Eksik_alan_varsayilanini_korur()
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(File1, "{\"Text\":\"x\",\"Bilinmeyen\":1}");
            var back = Store().Load();
            Assert.Equal("x", back.Text);
            Assert.Equal(7, back.Number);
        }

        [Theory]
        [InlineData("{\"Number\":")]
        [InlineData("")]
        [InlineData("[1,2]")]
        [InlineData("{\"Number\":\"abc\"}")]
        public void Bozuk_dosyada_yedek_okunur_ve_bozuk_dosya_saklanir(string broken)
        {
            Store().Save(new Sample { Number = 1 });
            Store().Save(new Sample { Number = 2 });
            File.WriteAllText(File1, broken);
            Assert.Equal(1, Store().Load().Number);
            Assert.True(File.Exists(File1 + ".bozuk"));
        }

        [Fact]
        public void Bozuk_ana_dosya_saglam_yedegin_ustune_gecmez()
        {
            Store().Save(new Sample { Number = 1 });
            Store().Save(new Sample { Number = 2 });
            File.WriteAllText(File1, "bozuk");
            Store().Save(new Sample { Number = 3 });
            File.WriteAllText(File1, "yine bozuk");
            Assert.Equal(1, Store().Load().Number);
        }

        [Fact]
        public void Kilitli_dosyada_kayit_cokmez()
        {
            Store().Save(new Sample { Number = 1 });
            using (File.Open(File1, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Assert.False(Store().Save(new Sample { Number = 2 }));
            Assert.Equal(1, Store().Load().Number);
        }

        [Fact]
        public async System.Threading.Tasks.Task Acilista_kisa_sure_kilitli_dosya_beklenir()
        {
            Store().Save(new Sample { Number = 1 });
            Store().Save(new Sample { Number = 2 });
            var file = File.Open(File1, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            var release = System.Threading.Tasks.Task.Run(() => { System.Threading.Thread.Sleep(250); file.Dispose(); });
            Assert.Equal(2, Store().Load().Number);
            await release;
        }

        [Fact]
        public void Acilista_okunamayan_kayit_sonraki_kayitlarda_kaybolmaz()
        {
            Store().Save(new Sample { Number = 42 });
            var store = Store();
            using (File.Open(File1, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) store.Load();
            for (var i = 0; i < 3; i++) Assert.True(store.Save(new Sample { Number = i }));
            Assert.Contains(Directory.GetFiles(_folder), f => File.ReadAllText(f).Contains("42"));
        }

        public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }
    }
}
