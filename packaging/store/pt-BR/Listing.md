# LinkPicker

## Short description

Abra links pessoais e de trabalho em perfis diferentes. Escolha o navegador, crie regras ou deixe um agente escolher pelo MCP integrado.

## Description

Um colega manda o link de um projeto enquanto sua conta pessoal está aberta no navegador. Escolha o perfil de trabalho antes de abrir a página ou salve essa escolha para os projetos da equipe no GitHub. O restante do site pode continuar no perfil pessoal.

Crie regras por site, seção, página ou aplicativo de origem. Use “Sempre perguntar” para as exceções. Teste um endereço nas configurações para ver qual regra se aplica sem acessar a página.

Com o servidor MCP integrado, um agente pode escolher um perfil na janela de seleção já aberta, abrir um link diretamente ou editar uma regra. Na primeira execução pelo menu Iniciar, o LinkPicker se registra nos clientes que detectar entre Codex, VS Code, Claude Code, Cursor e OpenCode. Os agentes conectados podem solicitar URLs completas. Gerencie o acesso em Configurações → Agentes.

O LinkPicker aplica as regras localmente, não guarda o histórico de links e não envia telemetria. O código-fonte está disponível sob a licença Apache 2.0.

No Windows, defina o LinkPicker como padrão para HTTP, HTTPS, .html e .htm. Arquivos HTML locais sempre abrem o seletor. É preciso ter um navegador instalado. O suporte a perfis varia conforme o navegador.

## Features

- Escolha do navegador e do perfil com o mouse ou as teclas de 1 a 9
- Pesquisa, renomeação, organização e ocultação de perfis
- Regras por site, seção, página e aplicativo de origem
- Exceções com “Sempre perguntar” e escolha pontual com Shift
- Teste de regras sem abrir a página
- MCP integrado para gerenciar links, regras e a janela de seleção
- Cópia do endereço completo com Ctrl+C
- Janela privada com Alt + clique nos navegadores compatíveis
- Importação e exportação das configurações em JSON
- 13 idiomas e suporte aos temas claro e escuro do Windows

## Release notes

No tema claro, o logotipo da Red Rat in Hat agora usa letras escuras sobre o fundo da janela. Removemos o retângulo preto.

## Keywords

seletor de navegador
perfis de navegador
abrir links
navegador padrão
perfil de trabalho
regras de links
MCP

## Screenshot captions

1. Escolha o navegador e o perfil antes de abrir um link.
2. Renomeie os perfis de trabalho e pessoal, mude a ordem ou oculte os que não usa.
3. Escolha um perfil para o GitHub, outro para os projetos da equipe e uma exceção para a página de configurações.
4. Na aba Agentes, ative ou desative o acesso via MCP para cada cliente.
5. Veja qual perfil abriria um link do Slack. O teste é local e não acessa a página.
6. Defina o LinkPicker como padrão para HTTP, HTTPS, .html e .htm no Windows.
