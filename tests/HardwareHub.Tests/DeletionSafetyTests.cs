using System.Diagnostics;
using System.IO;
using HardwareHub.Models;
using HardwareHub.Services;
using HardwareHub.ViewModels;
using Microsoft.Win32;
using Xunit;

namespace HardwareHub.Tests
{
    public class DeletionSafetyTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "hh_safety_" + Guid.NewGuid().ToString("N"));

        private readonly List<string> _junctions = new();

        public DeletionSafetyTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            // Remove os atalhos de pasta antes, sem entrar neles.
            foreach (var junction in _junctions) Directory.Delete(junction);
            if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
        }

        private string NewFile(string relative, string content = "dados")
        {
            string path = Path.Combine(_dir, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
            return path;
        }

        private string NewJunction(string name, string target)
        {
            string link = Path.Combine(_dir, name);
            using var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false
            })!;
            process.WaitForExit();
            Assert.Equal(0, process.ExitCode);
            _junctions.Add(link);
            return link;
        }

        private static DuplicateGroupViewModel Group(string content, params (string Path, bool Selected)[] files)
        {
            var group = new DuplicateGroupViewModel
            {
                FileSizeBytes = content.Length,
                HashHex = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(content)))
            };
            foreach (var (path, selected) in files)
                group.Files.Add(new DuplicateFileItemViewModel(new DuplicateFileEntry(path, content.Length, DateTime.UtcNow, DateTime.UtcNow), selected));
            return group;
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Duplicates_KeepTheLastCopy_WhenKeeperVanishedOrChanged(bool changeInsteadOfDelete)
        {
            string keep = NewFile("a.bin"), extra = NewFile("b.bin");
            var group = Group("dados", (keep, false), (extra, true));
            if (changeInsteadOfDelete) File.WriteAllText(keep, "outro");
            else File.Delete(keep);

            var result = StorageCleanerService.DeleteDuplicatesSafely(new[] { group }, sendToRecycleBin: false);

            Assert.Equal(0, result.DeletedCount);
            Assert.True(File.Exists(extra));
            Assert.Single(result.Skipped);
        }

        [Fact]
        public void Duplicates_DoNotDeleteTheSameFileSeenThroughAJunction()
        {
            string original = NewFile(Path.Combine("real", "a.bin"));
            string alias = Path.Combine(NewJunction("atalho", Path.Combine(_dir, "real")), "a.bin");

            var result = StorageCleanerService.DeleteDuplicatesSafely(
                new[] { Group("dados", (original, false), (alias, true)) }, sendToRecycleBin: false);

            Assert.Equal(0, result.DeletedCount);
            Assert.True(File.Exists(original));
        }

        [Theory]
        [InlineData(0, null)]
        [InlineData(3, "continuam na Lixeira")]
        public async Task CleanRecycleBin_ReportsItemsThatRemain(int itemsLeft, string? expectedWarning)
        {
            var rule = new CleanupRuleDef { Id = "lixeira", Titulo = "Lixeira", Especial = "lixeira" };
            bool emptied = false;
            // Ganchos falsos: o teste nunca toca na Lixeira real.
            var service = new StorageCleanerService(
                customRules: new[] { rule },
                recycleBinQuery: () => emptied
                    ? new CleanScanResult(itemsLeft * 100, itemsLeft, 0, null)
                    : new CleanScanResult(1000, 10, 0, null),
                recycleBinEmpty: _ => { emptied = true; return 0; });

            var result = await service.CleanRulesAsync(new[] { new CleanupItemViewModel(rule) { IsSelected = true } });

            Assert.Equal(10 - itemsLeft, result.FilesDeleted);
            if (expectedWarning == null) Assert.Empty(result.Errors);
            else Assert.Contains(expectedWarning, Assert.Single(result.Errors));
        }

        [Fact]
        public async Task Cleaner_SkipsTargetsReachedThroughAJunction()
        {
            string precious = NewFile(Path.Combine("documentos", "Cache", "importante.txt"));
            string link = NewJunction("app", Path.Combine(_dir, "documentos"));
            var rule = new CleanupRuleDef { Id = "t", Titulo = "t", Alvos = new() { new() { Caminho = Path.Combine(link, "Cache") } } };
            var service = new StorageCleanerService(customRules: new[] { rule });

            await service.CleanRulesAsync(new[] { new CleanupItemViewModel(rule) { IsSelected = true } });

            Assert.True(File.Exists(precious));
            Assert.NotNull(service.ScanRule(rule).Note);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Cleaner_RespectsPendingWindowsUpdate(bool pending)
        {
            string file = NewFile(Path.Combine("download", "pacote.cab"));
            var rule = new CleanupRuleDef
            {
                Id = "t", Titulo = "t", PularSeAtualizacaoPendente = true,
                Alvos = new() { new() { Caminho = Path.GetDirectoryName(file)! } }
            };
            var service = new StorageCleanerService(customRules: new[] { rule }, updatePendingHook: () => pending);

            await service.CleanRulesAsync(new[] { new CleanupItemViewModel(rule) { IsSelected = true } });

            Assert.Equal(pending, File.Exists(file));
        }

        [Fact]
        public async Task Cleaner_ReportsFilesItCouldNotDelete()
        {
            string file = NewFile(Path.Combine("cache", "em-uso.tmp"));
            var rule = new CleanupRuleDef { Id = "t", Titulo = "t", Alvos = new() { new() { Caminho = Path.GetDirectoryName(file)! } } };
            var service = new StorageCleanerService(customRules: new[] { rule });
            using var locked = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None);

            var result = await service.CleanRulesAsync(new[] { new CleanupItemViewModel(rule) { IsSelected = true } });

            Assert.Single(result.Errors);
        }

        [Fact]
        public void EmbeddedCleanupCatalog_ProtectsUpdatesAndHasOnlyWorkingItems()
        {
            var rules = StorageCleanerService.LoadEmbeddedCleanupRules();

            Assert.True(rules.Single(r => r.Id == "cache-windows-update").PularSeAtualizacaoPendente);
            Assert.True(rules.Single(r => r.Id == "instalacao-temporaria-windows").PularSeAtualizacaoPendente);
            // Todo item precisa ter algo a apagar ou uma ação própria implementada
            Assert.All(rules, r => Assert.True(r.Alvos.Count > 0 || r.Especial is "lixeira" or "dism-componentes", r.Id));
        }

        [Fact]
        public void WindowsOld_IgnoresOnlyDesktopIniAndTheTemplateProfile()
        {
            string users = Path.Combine(_dir, "Users");
            NewFile(Path.Combine("Users", "desktop.ini"));
            NewFile(Path.Combine("Users", "Default", "NTUSER.DAT"));
            Assert.False(StorageCleanerService.HasPersonalFiles(users));

            NewFile(Path.Combine("Users", "maria", "Documents", "carta.txt"));
            Assert.True(StorageCleanerService.HasPersonalFiles(users));
        }

        [Fact]
        public void RecycleBin_AsksBeforeDestroyingForGood()
        {
            const ushort wantNukeWarning = 0x4000;
            Assert.Equal(wantNukeWarning, RecycleBin.Flags & wantNukeWarning);
        }

        [Fact]
        public async Task ViewModels_DeleteNothingWhenTheUserSaysNo()
        {
            string cached = NewFile(Path.Combine("cache", "x.tmp"));
            var rule = new CleanupRuleDef { Id = "t", Titulo = "Regra", Recomendado = true, Alvos = new() { new() { Caminho = Path.GetDirectoryName(cached)! } } };
            var storage = new StorageToolsViewModel(new StorageCleanerService(customRules: new[] { rule })) { Confirm = (_, _) => false };
            await storage.CleanSelectedAsync();

            string keep = NewFile("a.bin"), extra = NewFile("b.bin");
            storage.DuplicateGroups.Add(Group("dados", (keep, false), (extra, true)));
            storage.SendDuplicatesToRecycleBin = false;
            await storage.DeleteSelectedDuplicatesAsync();

            Assert.True(File.Exists(cached));
            Assert.True(File.Exists(extra));

            storage.Confirm = (_, _) => true;
            await storage.DeleteSelectedDuplicatesAsync();
            Assert.False(File.Exists(extra));
            Assert.True(File.Exists(keep));

            string leftover = NewFile(Path.Combine("sobra", "x.dat"));
            var programs = new ProgramsStartupViewModel(
                uninstallerService: new ProgramUninstallerService(Path.Combine(_dir, "backups"), new InMemoryRegistryBackend()))
            { Confirm = (_, _) => false };
            programs.FoundLeftovers.Add(new ProgramLeftoverItem { Kind = LeftoverKind.File, Path = leftover });
            await programs.CleanSelectedLeftoversAsync();
            Assert.True(File.Exists(leftover));
        }

        [Fact]
        public async Task LeftoversOfAnInstalledProgram_ComeUnchecked()
        {
            var registry = new InMemoryRegistryBackend();
            string key = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Instalado";
            registry.Write(key, "DisplayName", RegistryValueKind.String, "Instalado");
            var programs = new ProgramsStartupViewModel(
                uninstallerService: new ProgramUninstallerService(Path.Combine(_dir, "backups"), registry));
            programs.SelectedProgram = new InstalledProgramItem { KeyId = key, RegistryPath = key, Name = "Instalado" };

            await programs.ScanLeftoversForSelectedAsync();

            Assert.NotEmpty(programs.FoundLeftovers);
            Assert.All(programs.FoundLeftovers, l => Assert.False(l.IsSelected));
        }
    }
}
