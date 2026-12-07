# Entrelinhas — Frontend

Aplicação Angular para organizar o catálogo pessoal, acompanhar leituras, avaliar livros concluídos e definir metas anuais.

## Executar localmente

1. Inicie a API em `http://localhost:5000` conforme as instruções do README da raiz.
2. Na raiz do repositório, instale as dependências e inicie o Angular:

   ```powershell
   npm --prefix frontend install
   npm --prefix frontend start
   ```

3. Abra `http://localhost:4200`. O proxy configurado em `proxy.conf.json` encaminha `/api` para a API local.

Para validar a compilação de produção, execute `npm --prefix frontend run build` na raiz do repositório.
