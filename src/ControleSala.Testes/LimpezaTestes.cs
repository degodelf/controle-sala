using ControleSala.Comum;
using Xunit;

namespace ControleSala.Testes;

public class LimpezaConfigTestes
{
    [Fact]
    public void Serializar_e_desserializar()
    {
        var c = new LimpezaConfig { Downloads = true, Documentos = false, Excecoes = ["Trabalhos"], Agendada = true, Dias = [1, 3, 5], Hora = "17:30" };
        var volta = LimpezaConfig.Desserializar(c.Serializar())!;
        Assert.True(volta.Downloads);
        Assert.False(volta.Documentos);
        Assert.Equal(["Trabalhos"], volta.Excecoes);
        Assert.Equal([1, 3, 5], volta.Dias);
        Assert.Equal("17:30", volta.Hora);
    }

    [Fact]
    public void Serializar_inclui_opcoes_do_defender()
    {
        var c = new LimpezaConfig { AtualizarDefender = true, VerificarDefender = true, DefenderVarreduraCompleta = true };
        var volta = LimpezaConfig.Desserializar(c.Serializar())!;
        Assert.True(volta.AtualizarDefender);
        Assert.True(volta.VerificarDefender);
        Assert.True(volta.DefenderVarreduraCompleta);
    }

    [Fact]
    public void Defender_desligado_por_padrao()
    {
        var c = new LimpezaConfig();
        Assert.False(c.AtualizarDefender);
        Assert.False(c.VerificarDefender);
    }

    [Theory]
    [InlineData("18:00", true)]
    [InlineData("07:05", true)]
    [InlineData("23:59", true)]
    [InlineData("24:00", false)]
    [InlineData("7:00", false)]
    [InlineData("abc", false)]
    [InlineData("", false)]
    public void Hora_valida(string hora, bool esperado) => Assert.Equal(esperado, LimpezaConfig.HoraValida(hora));

    [Fact]
    public void Resumo_agenda()
    {
        Assert.Equal("Agendamento desligado", new LimpezaConfig { Agendada = false }.ResumoAgenda());
        Assert.Equal("Seg, Qua, Sex às 18:00", new LimpezaConfig { Agendada = true, Dias = [5, 1, 3], Hora = "18:00" }.ResumoAgenda());
    }

    [Fact]
    public void Existe_so_depois_de_alguem_salvar()
    {
        string arquivo = Path.Combine(Path.GetTempPath(), "cs-limpeza-" + Guid.NewGuid().ToString("N") + ".json");
        Assert.False(LimpezaConfig.Existe(arquivo));
        new LimpezaConfig().Salvar(arquivo);
        Assert.True(LimpezaConfig.Existe(arquivo));
        File.Delete(arquivo);
    }

    [Fact]
    public void Desserializar_lixo_devolve_nulo() => Assert.Null(LimpezaConfig.Desserializar("não é json"));
}

public class TravaDeLimpezaTestes
{
    [Fact]
    public void Segunda_limpeza_so_comeca_depois_que_a_primeira_termina()
    {
        var trava = new TravaDeLimpeza();
        Assert.True(trava.TentarPegar());
        Assert.False(trava.TentarPegar());
        trava.Soltar();
        Assert.True(trava.TentarPegar());
    }
}

public class PermissaoDoPapelTestes
{
    [Fact]
    public void Aluno_le_o_papel_de_parede_sem_ver_o_resto_da_pasta()
    {
        string pasta = Path.Combine(Path.GetTempPath(), "cs-papel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        string papel = Path.Combine(pasta, "papel-de-parede.png");
        File.WriteAllBytes(papel, [1, 2, 3]);
        var info = new DirectoryInfo(pasta);
        try
        {
            ConfigAgente.PermitirLeitura(papel);
            ConfigAgente.RestringirPasta(pasta);    // igual ao PC do aluno: só administradores e SYSTEM

            Assert.Equal([1, 2, 3], File.ReadAllBytes(papel));
            var conta = new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent());
            if (!conta.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator))
                Assert.Throws<UnauthorizedAccessException>(() => Directory.GetFiles(pasta));
        }
        finally
        {
            var regras = info.GetAccessControl();
            regras.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(System.Security.Principal.WindowsIdentity.GetCurrent().User!,
                System.Security.AccessControl.FileSystemRights.FullControl,
                System.Security.AccessControl.InheritanceFlags.ContainerInherit | System.Security.AccessControl.InheritanceFlags.ObjectInherit,
                System.Security.AccessControl.PropagationFlags.None, System.Security.AccessControl.AccessControlType.Allow));
            info.SetAccessControl(regras);
            Directory.Delete(pasta, true);
        }
    }
}

public sealed class LimpezaArquivosTestes : IDisposable
{
    readonly string _raiz = Path.Combine(Path.GetTempPath(), "cs-limpeza-" + Guid.NewGuid().ToString("N"));

    readonly List<string> _atalhos = [];

    public void Dispose()
    {
        foreach (var atalho in _atalhos.Where(Directory.Exists)) Directory.Delete(atalho);   // só o atalho, sem o destino
        if (Directory.Exists(_raiz)) Directory.Delete(_raiz, true);
    }

    string Criar(params string[] partes)
    {
        string p = Path.Combine([_raiz, .. partes]);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, "x");
        return p;
    }

    [Fact]
    public void Esvaziar_apaga_arquivos_e_subpastas()
    {
        Criar("Downloads", "a.pdf");
        Criar("Downloads", "sub", "b.txt");
        int n = LimpezaArquivos.EsvaziarPasta(Path.Combine(_raiz, "Downloads"), []);
        Assert.True(n >= 2);
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(_raiz, "Downloads")));
        Assert.True(Directory.Exists(Path.Combine(_raiz, "Downloads"))); // a pasta em si fica
    }

    [Fact]
    public void Esvaziar_respeita_excecoes()
    {
        Criar("Documents", "apagar.txt");
        Criar("Documents", "Trabalhos", "prova.docx");
        Criar("Documents", "NÃO APAGAR.pdf");
        LimpezaArquivos.EsvaziarPasta(Path.Combine(_raiz, "Documents"), ["Trabalhos", "NÃO APAGAR.pdf"]);
        Assert.False(File.Exists(Path.Combine(_raiz, "Documents", "apagar.txt")));
        Assert.True(Directory.Exists(Path.Combine(_raiz, "Documents", "Trabalhos")));      // exceção por pasta
        Assert.True(File.Exists(Path.Combine(_raiz, "Documents", "NÃO APAGAR.pdf")));        // exceção por arquivo
    }

    [Fact]
    public void Excecao_nao_diferencia_maiusculas()
    {
        Criar("Desktop", "MeuTrabalho");
        LimpezaArquivos.EsvaziarPasta(Path.Combine(_raiz, "Desktop"), ["meutrabalho"]);
        Assert.True(File.Exists(Path.Combine(_raiz, "Desktop", "MeuTrabalho")));
    }

    [Fact]
    public void Excecao_vale_sem_a_extensao_que_o_windows_esconde()
    {
        string atalho = Criar("Desktop", "Trabalhos.lnk");
        string prova = Criar("Desktop", "prova.docx");
        string outro = Criar("Desktop", "outro.docx");
        LimpezaArquivos.EsvaziarPasta(Path.Combine(_raiz, "Desktop"), ["Trabalhos", "prova", " "]);
        Assert.True(File.Exists(atalho));
        Assert.True(File.Exists(prova));
        Assert.False(File.Exists(outro));
    }

    string Arquivo(string conteudo, System.Text.Encoding codificacao, params string[] partes)
    {
        string p = Criar(partes);
        File.WriteAllBytes(p, [0x4C, 0, 0, 0, .. codificacao.GetBytes(conteudo), 0, 0]);
        return p;
    }

    [Fact]
    public void Atalho_para_pasta_de_rede_fica_e_os_outros_saem()
    {
        string rede = Arquivo(@"\\SERVIDOR\Trabalhos", System.Text.Encoding.Unicode, "Desktop", "Trabalhos.lnk");
        string redeAnsi = Arquivo(@"\\10.100.37.5\compartilhada\8A", System.Text.Encoding.Latin1, "Desktop", "Turma 8A.lnk");
        string urlRede = Arquivo("[InternetShortcut]\r\nURL=file://servidor/trabalhos/", System.Text.Encoding.ASCII, "Desktop", "Trab.url");
        string local = Arquivo(@"C:\Windows\System32\notepad.exe", System.Text.Encoding.Unicode, "Desktop", "Bloco.lnk");
        string site = Arquivo("[InternetShortcut]\r\nURL=https://jogo.com/", System.Text.Encoding.ASCII, "Desktop", "Jogo.url");
        string longo = Arquivo(@"\\?\C:\Users\aluno\jogo.exe", System.Text.Encoding.Unicode, "Desktop", "Longo.lnk");

        LimpezaArquivos.EsvaziarPasta(Path.Combine(_raiz, "Desktop"), []);

        Assert.True(File.Exists(rede));
        Assert.True(File.Exists(redeAnsi));
        Assert.True(File.Exists(urlRede));
        Assert.False(File.Exists(local));
        Assert.False(File.Exists(site));
        Assert.False(File.Exists(longo));
    }

    [Fact]
    public void Atalho_de_verdade_para_a_rede_e_reconhecido()
    {
        string lnk = Path.Combine(_raiz, "Desktop", "Trabalhos.lnk");
        Directory.CreateDirectory(Path.GetDirectoryName(lnk)!);
        string script = $"$a=(New-Object -ComObject WScript.Shell).CreateShortcut('{lnk}'); $a.TargetPath='\\\\servidor-escola\\Trabalhos'; $a.Save()";
        using var ps = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe",
            ["-NoProfile", "-NonInteractive", "-Command", script]) { CreateNoWindow = true, UseShellExecute = false })!;
        ps.WaitForExit(30000);
        Assert.True(File.Exists(lnk), "o Windows não criou o atalho de teste");
        Assert.True(LimpezaArquivos.AtalhoDeRede(lnk));
    }

    [Fact]
    public void Pasta_compartilhada_na_rede_nunca_e_apagada()
    {
        string desktop = Path.Combine(_raiz, "Desktop");
        string trabalho = Criar("Desktop", "Trabalhos", "prova do joão.docx");
        string dentro = Criar("Desktop", "Turmas", "8A", "redação.docx");
        string lixo = Criar("Desktop", "jogo.exe");
        var compartilhadas = new[] { Path.Combine(desktop, "Trabalhos"), Path.Combine(desktop, "Turmas", "8A") };

        LimpezaArquivos.EsvaziarPasta(desktop, [], compartilhadas);

        Assert.True(File.Exists(trabalho));
        Assert.True(File.Exists(dentro));       // a pasta "Turmas" tem uma compartilhada dentro: fica inteira
        Assert.False(File.Exists(lixo));

        Criar("Desktop", "outro.txt");
        Assert.Equal(0, LimpezaArquivos.EsvaziarPasta(desktop, [], [desktop + "\\"])); // a própria Área de Trabalho compartilhada
        Assert.True(File.Exists(Path.Combine(desktop, "outro.txt")));
    }

    [Fact]
    public void Le_o_caminho_dos_compartilhamentos_do_registro()
    {
        var pastas = LimpezaArquivos.PastasCompartilhadas(
        [
            ["CSCFlags=0", "MaxUses=4294967295", @"Path=C:\Users\aluno\Desktop\Trabalhos", "Permissions=0", "ShareName=Trabalhos", "Type=0"],
            ["Path=C:\\", "ShareName=Disco"],
            ["ShareName=SemCaminho"],
        ]);
        Assert.Equal([@"C:\Users\aluno\Desktop\Trabalhos"], pastas);
        Assert.NotNull(LimpezaArquivos.PastasCompartilhadas()); // lê o registro deste PC sem quebrar
    }

    [Fact]
    public void Esvaziar_pasta_inexistente_nao_quebra() =>
        Assert.Equal(0, LimpezaArquivos.EsvaziarPasta(Path.Combine(_raiz, "NaoExiste"), []));

    string Atalho(string destino, params string[] partes)
    {
        string p = Path.Combine([_raiz, .. partes]);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        using var cmd = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{p}\" \"{destino}\"")
            { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!;
        cmd.WaitForExit();
        Assert.Equal(0, cmd.ExitCode);
        _atalhos.Add(p);
        return p;
    }

    [Fact]
    public void Pasta_trocada_por_atalho_nao_e_esvaziada()
    {
        string doWindows = Criar("Windows", "sistema.dll");
        string pasta = Atalho(Path.GetDirectoryName(doWindows)!, "perfil", "Documents");

        Assert.Equal(0, LimpezaArquivos.EsvaziarPasta(pasta, []));
        Assert.True(File.Exists(doWindows));
    }

    [Fact]
    public void Atalho_dentro_da_pasta_some_sem_tocar_no_destino()
    {
        string doWindows = Criar("Windows", "sistema.dll");
        File.SetAttributes(doWindows, FileAttributes.ReadOnly);
        string atalho = Atalho(Path.GetDirectoryName(doWindows)!, "perfil", "Documents", "atalho");

        LimpezaArquivos.EsvaziarPasta(Path.Combine(_raiz, "perfil", "Documents"), []);

        Assert.False(Directory.Exists(atalho));
        Assert.True(File.Exists(doWindows));
        Assert.True(File.GetAttributes(doWindows).HasFlag(FileAttributes.ReadOnly));
        File.SetAttributes(doWindows, FileAttributes.Normal);
    }

    [Fact]
    public void Caminho_que_passa_por_atalho_sai_da_lista()
    {
        string doWindows = Criar("Windows", "Local", "Temp", "sistema.dll");
        string perfil = Path.Combine(_raiz, "perfil");
        Criar("perfil", "Downloads", "a.pdf");
        Atalho(Path.Combine(_raiz, "Windows"), "perfil", "AppData");

        var pastas = LimpezaArquivos.PastasParaEsvaziar(perfil, new LimpezaConfig { Temporarios = true });

        Assert.Contains(Path.Combine(perfil, "Downloads"), pastas);
        Assert.DoesNotContain(Path.Combine(perfil, "AppData", "Local", "Temp"), pastas);
        Assert.True(File.Exists(doWindows));
    }

    [Fact]
    public void Caminhos_comuns_nao_contam_como_atalho()
    {
        string f = Criar("perfil", "Downloads", "a.pdf");
        Assert.False(LimpezaArquivos.PassaPorAtalho(Path.Combine(_raiz, "perfil"), f));
        Assert.False(LimpezaArquivos.PassaPorAtalho(Path.Combine(_raiz, "perfil"), Path.Combine(_raiz, "perfil", "NaoExiste", "x")));
    }

    [Fact]
    public void Remover_apaga_readonly()
    {
        string f = Criar("ro.txt");
        File.SetAttributes(f, FileAttributes.ReadOnly);
        Assert.True(LimpezaArquivos.Remover(f));
        Assert.False(File.Exists(f));
    }

    [Fact]
    public void Arquivo_aberto_conta_como_ficou_e_o_resto_sai()
    {
        string aberto = Criar("perfil", "Desktop", "trabalho.docx");
        Criar("perfil", "Desktop", "foto.png");
        Criar("perfil", "Desktop", "pasta", "dentro.txt");
        using (new FileStream(aberto, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var r = LimpezaArquivos.Esvaziar(Path.Combine(_raiz, "perfil", "Desktop"), []);
            Assert.Equal((2, 1), r);
        }
        Assert.True(File.Exists(aberto));
    }

    [Fact]
    public void Excecao_nao_conta_como_ficou()
    {
        Criar("perfil", "Documents", "Trabalhos", "a.txt");
        Assert.Equal((0, 0), LimpezaArquivos.Esvaziar(Path.Combine(_raiz, "perfil", "Documents"), ["Trabalhos"]));
    }

    [Theory]
    [InlineData(@"%USERPROFILE%\Desktop", @"C:\Users\PC 17\Desktop")]
    [InlineData(@"%userprofile%\OneDrive\Área de Trabalho", @"C:\Users\PC 17\OneDrive\Área de Trabalho")]
    [InlineData(@"C:\Users\PC 17\OneDrive\Documentos\", @"C:\Users\PC 17\OneDrive\Documentos")]
    [InlineData(@"D:\Alunos\Desktop", @"D:\Alunos\Desktop")]
    [InlineData(@"%OneDrive%\Desktop", null)]
    [InlineData("", null)]
    [InlineData(@"Desktop", null)]
    public void Onde_fica_le_o_valor_do_registro_com_a_pasta_do_aluno(string valor, string? esperado) =>
        Assert.Equal(esperado, LimpezaArquivos.OndeFica(valor, @"C:\Users\PC 17"));

    [Fact]
    public void Relato_de_cada_pasta_avisa_o_que_ficou_e_onde_a_pasta_fica_de_verdade()
    {
        var c = new LimpezaConfig { Downloads = true, AreaTrabalho = true, Documentos = true, Temporarios = false };
        var pastas = LimpezaArquivos.PastasDaLimpeza(@"C:\Users\aluno", c);
        Assert.Equal(["Downloads", "Área de Trabalho", "Documentos"], pastas.Select(p => p.Nome));
        var (downloads, area, documentos) = (pastas[0], pastas[1], pastas[2]);

        Assert.Equal("Downloads: 5 apagados.", LimpezaArquivos.Relato(downloads, @"C:\Users\aluno\Downloads", (5, 0)));
        Assert.Equal("Documentos: 3 apagados, 2 ficaram (abertos em algum programa ou sem permissão).",
            LimpezaArquivos.Relato(documentos, null, (3, 2)));
        string noOneDrive = LimpezaArquivos.Relato(area, @"C:\Users\aluno\OneDrive\Área de Trabalho", (0, 0));
        Assert.StartsWith("Área de Trabalho: 0 apagados. ATENÇÃO:", noOneDrive);
        Assert.Contains(@"C:\Users\aluno\OneDrive\Área de Trabalho", noOneDrive);
        Assert.Equal("Documentos: a pasta não existe.", LimpezaArquivos.Relato(documentos, null, null));
        Assert.Equal("Downloads: não limpa (a pasta é um atalho para outro lugar).",
            LimpezaArquivos.Relato(downloads with { Atalho = true }, null, null));
    }

    [Fact]
    public void Pastas_para_esvaziar_segue_a_config()
    {
        var c = new LimpezaConfig { Downloads = true, AreaTrabalho = false, Documentos = true, Temporarios = true };
        var pastas = LimpezaArquivos.PastasParaEsvaziar("C:\\Users\\aluno", c);
        Assert.Contains("C:\\Users\\aluno\\Downloads", pastas);
        Assert.Contains("C:\\Users\\aluno\\Documents", pastas);
        Assert.Contains(Path.Combine("C:\\Users\\aluno", "AppData", "Local", "Temp"), pastas);
        Assert.DoesNotContain("C:\\Users\\aluno\\Desktop", pastas);
    }

    [Fact]
    public void Caminhos_de_navegadores_incluem_chrome_edge()
    {
        var alvos = LimpezaArquivos.CaminhosNavegadores("C:\\Users\\aluno");
        Assert.Contains(alvos, a => a.Contains("Chrome") && a.Contains("Cache"));
        Assert.Contains(alvos, a => a.Contains("Chrome") && a.EndsWith("Cookies"));
        Assert.Contains(alvos, a => a.Contains("Edge") && a.EndsWith("History"));
    }
}
