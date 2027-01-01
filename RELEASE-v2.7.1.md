Suporte ao pacote ANR 0.2.x (beta, com FG + Super Resolution + Ray Reconstruction) e correção do erro de limite de consultas do GitHub.

## Novidades
- **Pacote ANR 0.2.x:** o programa agora baixa, importa e instala o `anr-0.2.x-optiscaler-full.zip` (por exemplo, *ANR 0.2.1 Beta*), além do formato antigo `anr-fg-V.B##-full.zip`. A pasta do produto (`Apex Neural Rendering` ou `Apex Neural Rendering FG`) é detectada dentro do próprio `.zip`.
- **Migração automática:** ao instalar o ANR 0.2.x num jogo que tinha o FG V.B##, o seu `nr_fg.ini` é mantido, o `anr_sr.ini` (novo) também é preservado nas próximas instalações e a pasta antiga é limpa. As gravações (`captures`) não são apagadas.
- **Instalação pelo instalador oficial:** jogos instalados com o `install.cmd` do ANR 0.2.x aparecem como instalados e podem ser atualizados ou desinstalados pelo programa.
- **Versão do pacote:** o selo **ATUALIZAR** e o *Verificar agora* entendem as duas numerações (V.B## e 0.2.x; a 0.2.x conta como mais nova).
- **Limite de consultas do GitHub:** as consultas agora são condicionais (as que não mudam não gastam o limite) e ficam em cache; se o limite estourar, o programa usa a última resposta salva. A mensagem de erro informa a hora em que o limite volta.
- **Token do GitHub (opcional):** em *Configurações*, cole um token grátis e sem permissões para subir o limite de 60 para 5000 consultas por hora (útil com VPN).
- **Reparar instalação:** só devolve o `OptiScaler.ini` antigo se ele ainda apontar para a pasta do pacote atual.
- **Build:** o `build.cmd` e o fluxo do GitHub Actions aceitam os dois formatos de pacote.

## Arquivos desta release
| Arquivo | Para que serve |
|---|---|
| `ANR-FG-Manager-Setup.exe` | Instalador completo (com o pacote). Recomendado. |
| `ANR-FG-Manager.exe` | Versão completa portátil. |
| `ANR-FG-Manager-Lean-Setup.exe` | Instalador enxuto (baixa o pacote na primeira execução). |
| `ANR-FG-Manager-Lean.exe` | Versão enxuta portátil. |

## Atualizar
Abra *vX.Y.Z · atualizações* no canto do cabeçalho > *Atualizar o programa*, ou rode o Setup de novo. Se a 0.2.x não aparecer, marque *Incluir pré-lançamentos* em *Configurações*.

## Avisos
- O pacote `anr-0.2.x-standalone.zip` (sem OptiScaler) não é gerenciado por este programa; use o `optiscaler-full`.
- As opções de Super Resolution e Ray Reconstruction ficam no `anr_sr.ini`, que a interface ainda não edita.
- O ANR 0.2.x é beta. Se algo der errado, use *Versões anteriores do pacote* para voltar ao FG V.B20.
- Os executáveis não são assinados digitalmente; o Windows SmartScreen pode pedir *Mais informações > Executar assim mesmo*.
- Projeto não oficial. ANR FG e OptiScaler pertencem aos seus autores e licenças.
