# Hardware HUB

Aplicativo para Windows 10 e 11 (x64), em C# e WPF sobre .NET 10, para monitorar o hardware, instalar programas e fazer manutenção do sistema. Requer execução como administrador.

## Telas

| Grupo | Telas |
|---|---|
| Início | Visão Geral, Pós-Formatação, Programas, Atualizar & Desinstalar |
| Meu PC | Sensores & Hardware, Saúde dos Discos, Bateria, Rede & DNS, Drivers & Update, Windows 11 Check, Saúde & Relatório |
| Sistema & Limpeza | Limpeza & Disco, Otimizações & Tweaks, Manutenção & Reparo, Inicialização, Backup p/ Formatar, Otimizar Discos, Pontos de Restauração |
| Testes | Estresse & Bench (3D), Periféricos & Tela, Capacidade Falsa |
| Outros | Novidades, Console / Logs |

A instalação de programas usa o `winget`. A leitura de temperaturas da CPU usa o driver PawnIO, instalado somente com a sua confirmação.

## Desenvolvimento

Requisito: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet build HardwareHub.slnx
dotnet test HardwareHub.slnx
```

Para compilar e abrir o aplicativo, execute `run.bat`. O executável de depuração fica em `src/HardwareHub/bin/Debug/net10.0-windows/win-x64/HardwareHub.exe`.

Para gerar o executável portátil único, execute `build_portable.ps1`. A saída fica em `dist/HardwareHub_Portable/`.

## Estrutura

| Pasta | Conteúdo |
|---|---|
| `src/HardwareHub/Models` | Modelos de dados |
| `src/HardwareHub/Services` | Acesso ao sistema, winget, sensores e atualização |
| `src/HardwareHub/ViewModels` | Estado e comandos das telas |
| `src/HardwareHub/Views` | Telas XAML |
| `src/HardwareHub/Resources` | Catálogos JSON, ícones, tema e instalador do PawnIO |
| `tests/HardwareHub.Tests` | Testes automatizados (xUnit) |

## Logs

Os logs ficam em `%LocalAppData%\HardwareHub\Logs`.

## Publicar uma versão

1. Atualize `Version`, `AssemblyVersion` e `FileVersion` no `HardwareHub.csproj`.
2. Adicione a entrada da versão em `Resources/Data/novidades.json`.
3. Faça o commit na `main`.
4. Envie a tag correspondente: `git tag v1.0.30` e depois `git push origin v1.0.30`.

A versão deve ser maior que a da última release publicada. Caso contrário, o atualizador não a oferece aos usuários.

A assinatura do executável é opcional. Para ativá-la, configure os segredos `SIGN_PFX_BASE64` e `SIGN_PFX_PASSWORD` no repositório.

## Principais dependências

* LibreHardwareMonitorLib
* WPF-UI
* System.Management
