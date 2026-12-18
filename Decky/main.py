# ======================================================================================================
#  ARQUIVO: GameModeSync/Decky/main.py
#  PARTE DE TRÁS do plugin do Decky. Não sincroniza nada sozinha: só conversa com o GameModeSync que já roda no
#  Deck (o serviço instalado pelo app), pela API local http://127.0.0.1:5061 (só de dentro do aparelho).
#  A senha da API fica em ~/.config/GameModeSync/api-token (o app cria; só o usuário lê).
# ======================================================================================================
import asyncio
import json
import os
import urllib.error
import urllib.request
import urllib.parse

import decky

PORTA = 5061


def _token():
    caminho = os.path.join(decky.DECKY_USER_HOME, ".config", "GameModeSync", "api-token")
    with open(caminho, "r", encoding="utf-8") as f:
        return f.read().strip()


def _pedir(metodo, rota):
    dados = b"" if metodo == "POST" else None
    req = urllib.request.Request("http://127.0.0.1:%d%s" % (PORTA, rota), data=dados, method=metodo,
                                 headers={"X-GMH-Token": _token()})
    timeout = 900
    if rota == "/api/estado":
        timeout = 10
    elif rota == "/api/estado?forcar=1":
        timeout = 65  # O serviço pode aguardar até 60 s no pedido manual.
    with urllib.request.urlopen(req, timeout=timeout) as r:
        return json.loads(r.read().decode("utf-8"))


async def _chamar(metodo, rota):
    try:
        return await asyncio.to_thread(_pedir, metodo, rota)
    except FileNotFoundError:
        return {"ok": False, "erro": "sem-token"}
    except urllib.error.HTTPError as e:
        return {"ok": False, "erro": "token" if e.code == 401 else "http-%d" % e.code}
    except (urllib.error.URLError, ConnectionError, TimeoutError):
        return {"ok": False, "erro": "desligado"}
    except Exception as e:  # nunca derrubar o plugin
        decky.logger.error("GameModeSync: %s" % e)
        return {"ok": False, "erro": str(e)}


def _id(texto):
    return "".join(c for c in str(texto) if c.isalnum())[:40]


class Plugin:
    async def abrindo(self, appid, nome, exe):
        query = urllib.parse.urlencode({"appid": _id(appid), "nome": nome[:160], "exe": exe[:1024]}, quote_via=urllib.parse.quote)
        return await _chamar("POST", "/api/abrindo?" + query)

    async def baixar_ao_abrir(self, ativo):
        return await _chamar("POST", "/api/baixar-ao-abrir?ativo=" + ("1" if ativo else "0"))

    async def reconexao(self):
        return await _chamar("GET", "/api/reconexao")

    async def estado(self, forcar=False):
        return await _chamar("GET", "/api/estado?forcar=1" if forcar else "/api/estado")

    async def sincronizar(self, jogo=""):
        return await _chamar("POST", "/api/sincronizar" + ("?id=" + _id(jogo) if jogo else ""))

    async def pendentes(self, tipo="enviar"):
        return await _chamar("POST", "/api/pendentes?tipo=" + ("baixar" if tipo == "baixar" else "enviar"))

    async def perfil(self, jogo, perfil):
        return await _chamar("POST", "/api/perfil?id=" + _id(jogo) + "&perfil=" + _id(perfil))

    async def versoes(self, jogo):
        return await _chamar("GET", "/api/versoes?id=" + _id(jogo))

    async def voltar(self, jogo, numero):
        return await _chamar("POST", "/api/voltar?id=" + _id(jogo) + "&v=" + str(int(numero)))

    async def enviar(self, jogo):
        return await _chamar("POST", "/api/enviar?id=" + _id(jogo))

    async def baixar(self, jogo):
        return await _chamar("POST", "/api/baixar?id=" + _id(jogo))

    async def _main(self):
        decky.logger.info("GameModeSync: plugin aberto")

    async def _unload(self):
        pass
