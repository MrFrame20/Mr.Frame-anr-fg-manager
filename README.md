# ANR FG Manager

Gerenciador para Windows do **ANR FG** (Apex Neural Rendering) com OptiScaler:
encontra os jogos instalados (Steam, Epic, GOG, Xbox, EA, Ubisoft e pastas suas),
instala/atualiza/desinstala o ANR FG em cada jogo, edita as configurações,
recomenda ajustes para a sua GPU e abre o jogo pelo botão **Jogar**.

Escrito em C# (.NET Framework 4.x), sem dependências: compila só com o `csc.exe` que já vem no Windows.

## Recursos
- Lista de jogos com ícone, banner (Steam; para os demais, busca na internet via SteamGridDB, Steam e Wikipédia), filtros e ordenação.
- Pode ficar na bandeja do sistema ao fechar a janela (opcional).
- Instalação e desinstalação do ANR FG com backup, detecção de proxy (`dxgi.dll` / `winmm.dll`).
- Editor do `nr_fg.ini` e do `OptiScaler.ini` (inclui a tecla do menu).
- Aba **Overlay FPS**: configure o overlay de FPS do OptiScaler de forma global ou por jogo; a configuração é mantida ao reinstalar/atualizar.
- Atualização do pacote ANR FG direto das releases de `apex-compute/ANR`.
- Verificação da instalação (selos REPARAR / ATUALIZAR), perfis (Qualidade, Desempenho...), ações em lote e diagnóstico em um clique.
- Log em cores com filtro; estado do FG no cabeçalho; iniciar com o Windows; backup das configurações; interface em português e inglês.
- Instalador próprio (`ANR-FG-Manager-Setup.exe`), sem precisar de administrador.

## Como compilar
1. Baixe o pacote **completo** da versão que quer embutir em
   <https://github.com/apex-compute/ANR/releases> (`anr-0.2.x-optiscaler-full.zip`, ou o antigo `anr-fg-V.B??-full.zip`) e coloque na raiz desta pasta.
2. Dê duplo clique em `build.cmd`.
3. Saem `ANR-FG-Manager-Setup.exe` (instalador) e `ANR-FG-Manager.exe` (portátil), também em `dist\`.

### Versão enxuta
`build.cmd lean` gera `ANR-FG-Manager-Lean.exe` e `ANR-FG-Manager-Lean-Setup.exe`, **sem** o pacote embutido
(não precisa do `.zip`). Na primeira execução o programa baixa o pacote oficial de `apex-compute/ANR`.

O pacote do ANR FG **não** faz parte deste repositório (é do Apex Compute) e por isso o `.gitignore` o ignora.

## Publicar uma versão
1. Aumente a versão em `src/PackageAndInstaller.cs` (`AppVersion`), `src/AssemblyInfo.cs` e `installer/SetupAssemblyInfo.cs`.
2. Rode `build.cmd`.
3. Em **Releases > Draft a new release**, crie a tag da versão (ex.: `v2.3.0`) e anexe
   `ANR-FG-Manager-Setup.exe` e `ANR-FG-Manager.exe` (com esses nomes).
4. Quem usa o programa recebe o aviso de atualização (configure o repositório em *atualizações*,
   ou troque `DefaultRepo` em `src/AppUpdater.cs`; o padrão já aponta para `MrFrame20/Mr.Frame-anr-fg-manager`).

## Build automático no GitHub
O arquivo `.github/workflows/release.yml` compila tudo quando você envia uma tag:

    git tag v2.7.0
    git push origin v2.7.0

O fluxo baixa o pacote `anr-fg-*-full.zip` mais recente de `apex-compute/ANR`, roda `build.cmd` e `build.cmd lean`
e cria a Release com os quatro `.exe`. Se existir um arquivo `RELEASE-v2.7.0.md` (o nome da tag), ele vira a descrição.
Não precisa de segredo nenhum: usa o `GITHUB_TOKEN` do próprio fluxo.

**Atenção:** a versão *completa* redistribui o pacote da Apex (que inclui o OptiScaler, GPL-3.0) dentro do `.exe`.
Confira as licenças e se isso é permitido antes de publicar; a versão *enxuta* evita o problema, pois baixa do repositório oficial.
Para assinar os `.exe` (evita avisos do SmartScreen) veja `SIGNING.md`.

## Aviso
Projeto não oficial, feito por um usuário. ANR FG e OptiScaler pertencem aos seus autores e licenças.
