#!/usr/bin/env python3
import json
import sys
from pathlib import Path

raiz = Path(sys.argv[1])
negocio = json.loads((raiz / "appsettings.json").read_text(encoding="utf-8-sig"))["Negocio"]
if negocio.get("Nif") or negocio.get("CorreoAvisos"):
    sys.exit("El paquete contiene datos privados de Negocio. Configúralos en el servidor.")
for archivo in raiz.rglob("*"):
    nombre = archivo.name.lower()
    if (nombre in {"appsettings.production.json", "secrets.json", ".env"}
            or nombre.startswith(".env.")
            or (nombre.startswith("appsettings.") and nombre.endswith(".local.json"))
            or nombre == "appsettings.local.json"
            or archivo.suffix.lower() in {".pfx", ".pem", ".key", ".p12", ".bak", ".bacpac", ".dacpac"}):
        sys.exit("Se ha detectado un archivo privado en el paquete. Publicación cancelada.")
