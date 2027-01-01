# Assinatura do .exe (opcional, mas recomendada)

Executáveis sem assinatura digital costumam acionar o SmartScreen do Windows
("O Windows protegeu o computador") e alguns antivírus. A assinatura não muda o programa:
só identifica quem o publicou. **Eu não consigo assinar por você**: depende de uma conta e
de um certificado seus. Este arquivo descreve o caminho mais simples.

## Opção gratuita para projetos de código aberto: SignPath Foundation

1. O repositório precisa ser público e ter uma licença de código aberto (veja a observação
   sobre o pacote embutido no `README.md`).
2. Peça a adesão em <https://signpath.org/> (programa para projetos open source).
3. Depois de aprovado, no painel do SignPath crie o projeto, a *signing policy* e um token de API.
4. No GitHub: *Settings > Secrets and variables > Actions*, crie o segredo `SIGNPATH_API_TOKEN`
   e, em *Variables*, `SIGNPATH_ORGANIZATION_ID`.
5. No `.github/workflows/release.yml`, depois do passo "Reunir os arquivos", envie os `.exe` ao SignPath
   com a ação oficial (`signpath/github-action-submit-signing-request`) e use os arquivos assinados
   na publicação. A documentação do SignPath traz o trecho exato para o seu projeto.

## Alternativas

- Certificado de assinatura de código pago (Sectigo, DigiCert, etc.) e `signtool sign` no fluxo.
- *Azure Trusted Signing*, se você tiver uma assinatura do Azure.

## Sem assinatura

Funciona normalmente. Na primeira execução, o SmartScreen pode pedir "Mais informações > Executar assim mesmo".
As Releases já mostram o SHA-256 de cada arquivo, que o próprio programa confere ao atualizar.
