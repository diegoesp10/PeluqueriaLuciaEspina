## Qué cambia

<!-- Lo que cambia para quien usa la aplicación. -->

## Antes de fusionar

- [ ] Cada cambio y bug corregido está anotado en `CHANGELOG.md` (en «Sin publicar» o en la versión que se publica).
- [ ] Si esta PR publica versión: `<Version>` de `Directory.Build.props` subida y «Sin publicar» pasada a `## [X.Y.Z] - AAAA-MM-DD`.
- [ ] Migraciones solo aditivas, revisadas y aplicadas en Azure antes de fusionar (si las hay; ver `docs/AZURE.md`).
- [ ] Pruebas en verde en local: `dotnet test tests/PeluqueriaLucia.Tests -c Release` y `node --test tests/PeluqueriaLucia.Tests/Web/*.test.cjs`.
