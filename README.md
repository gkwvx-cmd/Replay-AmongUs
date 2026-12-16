gkwvxYT — Among Us Replay

NDJSON Offline & Visualizador

Projeto de código aberto desenvolvido por gkwvxYT (gkwvx-cmd) para gravar, armazenar, ler e visualizar replays de partidas de Among Us.

O projeto possui duas partes principais:

- Visualizador offline: leitura, reconstrução e reprodução de partidas armazenadas em NDJSON, com testes automatizados em .NET 10.
- Plugin do jogo: integração com BepInEx/IL2CPP para capturar eventos e movimentos durante as partidas.

O objetivo é permitir que partidas possam ser registradas e analisadas posteriormente, sem depender de uma conexão com servidores externos.

---

Requisitos

Visualizador offline

- SDK .NET 10.0.
- Ambiente compatível com execução de aplicações .NET.
- xUnit para execução dos testes automatizados.

Plugin do jogo

- Among Us para PC ou Android.
- GKLauncher/Fusion com BepInEx IL2CPP compatível.
- Assemblies reais do BepInEx, Unity e IL2CPP correspondentes à instalação do jogo.
- Ferramenta de gerenciamento de arquivos, como ZArchiver no Android.

Importante: o projeto offline pode ser compilado e testado sem as DLLs proprietárias do jogo. Já a compilação do plugin exige as dependências reais da instalação utilizada.

---

Estrutura do projeto

A organização atual separa as responsabilidades do plugin e mantém o código compartilhado com o visualizador offline.

Plugin — "mod/"

Diretório| Responsabilidade
"mod/Hooks/"| Integração e captura de eventos do jogo
"mod/Models/"| Modelos e estruturas dos dados
"mod/Playback/"| Reprodução e reconstrução de partidas
"mod/Recording/"| Gravação das sessões
"mod/Storage/"| Armazenamento e leitura dos replays
"mod/UI/"| Interface e controles do visualizador dentro do jogo

Visualizador offline — "src/"

Contém a aplicação independente para leitura, análise e reprodução de arquivos NDJSON, compartilhando os componentes necessários com o plugin.

Testes — "tests/"

Contém testes automatizados com xUnit, incluindo partidas sintéticas e validações do armazenamento e da reprodução.

Integração contínua — ".github/workflows/"

Executa a compilação e os testes offline no GitHub Actions.

---

Funcionalidades

- Gravação de sessões de partidas.
- Registro de jogadores e identificadores.
- Captura de posições e movimentações.
- Registro de eliminações e respectivos eventos.
- Registro de reuniões e encerramento de partidas.
- Diferenciação entre saída da partida e resultado confirmado.
- Armazenamento em formato NDJSON.
- Validação defensiva dos arquivos.
- Limites de tamanho, quantidade de frames e integridade temporal.
- Reconstrução e interpolação de posições.
- Visualizador offline com timeline.
- Controles de pausa, avanço, retrocesso e velocidade.
- Representação visual original dos jogadores e mapa neutro.
- Histórico de eventos da partida.

A representação visual do replay utiliza elementos geométricos originais, sem depender da reprodução de recursos gráficos proprietários do jogo.

---

Formato dos replays

Os replays são armazenados no formato NDJSON, com registros separados por linha.

Os dados podem incluir:

- Cabeçalho e versão do replay.
- Informações da sessão.
- Jogadores e identificadores.
- Posições e coordenadas.
- Estado dos jogadores.
- Eventos da partida.
- Eliminações e reuniões.
- Encerramento ou saída da sessão.

O armazenamento possui validações para evitar a leitura de arquivos inválidos ou excessivamente grandes.

---

Instalação do plugin

A instalação depende da versão do BepInEx/Fusion utilizada e da estrutura de diretórios configurada no launcher.

1. Acesse a aba Actions do repositório.
2. Selecione uma execução concluída com sucesso.
3. Verifique os artefatos disponibilizados.
4. Baixe o pacote do plugin, quando houver um artefato de build validado.
5. Extraia o conteúdo.
6. Coloque a DLL na pasta de plugins da instalação BepInEx utilizada.
7. Inicie o jogo e verifique os logs do BepInEx.

Atenção: uma execução bem-sucedida dos testes offline não significa que a DLL do plugin foi compilada. O build do plugin precisa das referências reais de BepInEx Fusion, Unity e IL2CPP.

Não utilize DLLs de versões diferentes ou de instalações incompatíveis.

---

Onde os replays são salvos

Os arquivos são armazenados no diretório:

"BepInEx/GkwvxYtReplays/"

O caminho efetivo pode variar conforme a configuração da instalação do BepInEx/Fusion.

Os arquivos possuem extensão ".ndjson" e podem ser utilizados posteriormente pelo visualizador offline.

---

Compilar e executar offline

Executar os testes:

dotnet test tests/GkwvxYtReplay.Tests.csproj -c Release

Executar o visualizador:

dotnet run --project src/GkwvxYtReplay.csproj

Compilar o visualizador:

dotnet build src/GkwvxYtReplay.csproj -c Release

Compilar o plugin

O build do plugin depende das DLLs reais da instalação do BepInEx/Fusion.

A estrutura esperada deve conter as referências necessárias, como:

- "core/"
- "interop/"
- "unity-libs/"

Exemplo de compilação, ajustando o caminho para a instalação real:

dotnet build mod/GkwvxYtAmongUsReplay.csproj \
  -c Release \
  -p:BepInExPath="/caminho/da/instalacao/BepInEx"

As DLLs proprietárias do jogo e as dependências locais não são incluídas no repositório.

---

Estado da validação

- Testes offline: aprovados na última execução reportada (18 testes).
- Build offline: aprovado na última execução reportada.
- Verificação "git diff --check": aprovada na última execução reportada.
- Build do plugin com referências reais Fusion: pendente.
- Teste de carregamento dentro do Among Us: pendente.

Esses resultados devem ser atualizados após cada nova validação.

---

Licença e segurança

Este projeto é distribuído sob a GNU General Public License v3.0 (GPL-3.0).

Não envie ao repositório:

- DLLs proprietárias do jogo.
- Arquivos temporários de compilação.
- Tokens, senhas ou credenciais.
- Dados pessoais ou informações sensíveis.
- Assemblies privados de instalações do BepInEx/Fusion.

---

Créditos

Criador e desenvolvedor: gkwvxYT
Repositório: "gkwvx-cmd/Replay-AmongUs" (https://github.com/gkwvx-cmd/Replay-AmongUs)
Licença: GNU GPL v3.0
Tecnologias e referências: .NET, C#, BepInEx, Harmony e IL2CPP.

Agradecimentos às comunidades e aos projetos de código aberto que contribuíram para o desenvolvimento e aprendizado.

---

Aviso aos desenvolvedores

Você que deseja utilizar esta base em seu próprio projeto: respeite a licença, preserve os créditos e atribua devidamente a autoria ao criador original.

Não remova os créditos do gkwvxYT.

Este programa é software livre. Você pode modificar e redistribuir o código conforme os termos da GNU General Public License versão 3.0.

© gkwvxYT — Among Us Replay