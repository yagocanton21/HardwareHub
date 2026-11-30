using System.Windows;

namespace HardwareHub.Services
{
    /// <summary>Pergunta de confirmação antes de ações que apagam ou alteram dados.</summary>
    internal static class UserConfirmation
    {
        public static bool Ask(string title, string message) =>
            MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No)
                == MessageBoxResult.Yes;

        /// <summary>Primeiros itens de uma lista, para a mensagem não passar do tamanho da tela.</summary>
        public static string Bullets(IReadOnlyList<string> items, int max = 12)
        {
            var lines = items.Take(max).Select(i => $"• {i}").ToList();
            if (items.Count > max) lines.Add($"• … e mais {items.Count - max}");
            return string.Join("\n", lines);
        }
    }
}
