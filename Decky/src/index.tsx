// ======================================================================================================
//  ARQUIVO: GameModeSync/Decky/src/index.tsx
//  A TELA do plugin do Decky (menu de acesso rápido, botão "…" no Modo Jogo).
//  Mostra a nuvem, o automático e cada jogo deste Deck com o estado (mesmos textos e cores do app), e os botões
//  Enviar agora / Baixar agora / Sincronizar tudo. Num conflito, escolher qual vale (com confirmação).
//  Quem faz o trabalho é o GameModeSync instalado no Deck (serviço); o plugin só pede pela API local (main.py).
// ======================================================================================================
import { ButtonItem, ConfirmModal, Field, PanelSection, PanelSectionRow, showModal, staticClasses } from "@decky/ui";
import { callable, definePlugin, toaster } from "@decky/api";
import { useEffect, useRef, useState } from "react";
import { FaSync } from "react-icons/fa";

const perfil = callable<[string,string], Resposta>("perfil");
type Jogo = { ocupado?: boolean; perfis?: {id:string;nome:string}[]; id: string; nome: string; situacao: string; cor: string; texto: string; detalhe?: string; ultimo?: string };
type Estado = { atualizadoHa?: number; atualizando?: boolean; baixarAoAbrir?: boolean; ok: boolean; erro?: string; versao?: string; aparelho?: string; nuvem?: string; automatico?: boolean; rodando?: boolean; proximo?: number; jogos?: Jogo[] };
type Resposta = { ok: boolean; mensagem?: string; erro?: string };

type Versao = { numero: number; data: string; aparelho: string; paraSempre: boolean };
const versoes = callable<[string], Resposta & { versoes?: Versao[] }>("versoes");
const voltar = callable<[string, number], Resposta>("voltar");
let aberto: { appid: string; ids: string[]; nome: string } | undefined;
const abrindo = callable<[string,string,string], { ok: boolean; jogos?: string[]; baixados?: string[]; avisos?: string[] }>("abrindo");
const configurar = callable<[boolean], Resposta>("baixar_ao_abrir");
const reconexao = callable<[], { quando?: number; enviados?: number }>("reconexao");
const lerEstado = callable<[boolean], Estado>("estado");
const sincronizar = callable<[string], Resposta>("sincronizar");
const pendentes = callable<[string], Resposta>("pendentes");
const enviar = callable<[string], Resposta>("enviar");
const baixar = callable<[string], Resposta>("baixar");

// textos do plugin (os do estado de cada jogo já vêm traduzidos pelo app)
const idioma = (navigator.language || "pt").slice(0, 2);
const TXT: Record<string, Record<string, string>> = {
  pt: { atualizar: "Atualizar agora", carregando: "Atualizando…", idade: "Atualizado há {s} s", trocar: "Trocar save",
    reconectou: "save(s) enviado(s) depois que a internet voltou",
    agora: "Jogando agora", este: "Sincronizar este jogo", antigas: "Versões anteriores", vazio: "Sem versões anteriores", confirmar: "O save de agora vira cópia de segurança. Continuar?",
    abrir: "Baixar ao abrir o jogo", recebido: "Save novo baixado",
    desligado: "O GameModeSync não está rodando neste Deck. No Modo Desktop, abra o app GameModeSync → Configurações → Steam Deck → Instalar.",
    semToken: "Abra o app GameModeSync uma vez no Modo Desktop e clique em Instalar (Configurações → Steam Deck).",
    token: "A senha do plugin mudou. Reinicie o Deck ou o serviço do GameModeSync.",
    enviar: "Enviar agora", baixar: "Baixar agora", tudo: "Sincronizar tudo", jogos: "Jogos deste Deck", nenhum: "Nenhum jogo neste Deck ainda.",
    automatico: "Automático", desligadoAuto: "desligado", proximo: "próxima verificação em", sincronizando: "sincronizando…",
    sincronizar: "Sincronizar", ficarDeck: "Vale o do Deck", ficarNuvem: "Vale o da nuvem",
    confDeck: "O save DESTE Deck vai para a nuvem. O da nuvem vira versão antiga (dá para voltar).",
    confNuvem: "O save da NUVEM vem para este Deck. O do Deck fica guardado numa cópia antes.",
    continuar: "Continuar", cancelar: "Cancelar", feito: "Pronto", problema: "Não deu certo",
  },
  en: { atualizar: "Refresh now", carregando: "Updating…", idade: "Updated {s}s ago", trocar: "Switch save",
    reconectou: "save(s) uploaded after reconnecting",
    agora: "Now playing", este: "Sync this game", antigas: "Previous versions", vazio: "No previous versions", confirmar: "Your current save will be backed up. Continue?",
    abrir: "Download on launch", recebido: "New save downloaded",
    desligado: "GameModeSync isn't running on this Deck. In Desktop Mode, open the GameModeSync app → Settings → Steam Deck → Install.",
    semToken: "Open the GameModeSync app once in Desktop Mode and click Install (Settings → Steam Deck).",
    token: "The plugin password changed. Restart the Deck or the GameModeSync service.",
    enviar: "Send now", baixar: "Download now", tudo: "Sync everything", jogos: "Games on this Deck", nenhum: "No games on this Deck yet.",
    automatico: "Automatic", desligadoAuto: "off", proximo: "next check in", sincronizando: "syncing…",
    sincronizar: "Sync", ficarDeck: "Keep the Deck's", ficarNuvem: "Keep the cloud's",
    confDeck: "THIS Deck's save goes to the cloud. The cloud one becomes an old version (you can go back).",
    confNuvem: "The CLOUD save comes to this Deck. The Deck's save is copied first.",
    continuar: "Continue", cancelar: "Cancel", feito: "Done", problema: "It didn't work",
  },
  es: { atualizar: "Actualizar ahora", carregando: "Actualizando…", idade: "Actualizado hace {s} s", trocar: "Cambiar partida",
    reconectou: "partida(s) enviada(s) al volver internet",
    agora: "Jugando ahora", este: "Sincronizar este juego", antigas: "Versiones anteriores", vazio: "Sin versiones anteriores", confirmar: "Se guardará una copia de la partida actual. ¿Continuar?",
    abrir: "Descargar al abrir el juego", recebido: "Partida nueva descargada",
    desligado: "GameModeSync no está funcionando en este Deck. En el Modo Escritorio, abre la app GameModeSync → Configuración → Steam Deck → Instalar.",
    semToken: "Abre la app GameModeSync una vez en el Modo Escritorio y haz clic en Instalar (Configuración → Steam Deck).",
    token: "La contraseña del plugin cambió. Reinicia el Deck o el servicio de GameModeSync.",
    enviar: "Enviar ahora", baixar: "Descargar ahora", tudo: "Sincronizar todo", jogos: "Juegos de este Deck", nenhum: "Todavía no hay juegos en este Deck.",
    automatico: "Automático", desligadoAuto: "apagado", proximo: "próxima revisión en", sincronizando: "sincronizando…",
    sincronizar: "Sincronizar", ficarDeck: "Vale el del Deck", ficarNuvem: "Vale el de la nube",
    confDeck: "El save de ESTE Deck va a la nube. El de la nube pasa a versión anterior (se puede volver).",
    confNuvem: "El save de la NUBE viene a este Deck. El del Deck se guarda en una copia antes.",
    continuar: "Continuar", cancelar: "Cancelar", feito: "Listo", problema: "No funcionó",
  },
};
const t = (k: string) => (TXT[idioma] ?? TXT.en)[k] ?? TXT.pt[k];

const CORES: Record<string, string> = { verde: "#2FB36B", azul: "#3B8EEA", amarelo: "#E0A526", vermelho: "#E5484D", cinza: "#9AA3AF" };

function avisar(r: Resposta) {
  toaster.toast({ title: "GameModeSync", body: r.mensagem || (r.ok ? t("feito") : t("problema")) });
}

function perguntar(titulo: string, texto: string, sim: () => void) {
  showModal(<ConfirmModal strTitle={titulo} strDescription={texto} strOKButtonText={t("continuar")} strCancelButtonText={t("cancelar")} onOK={sim} />);
}

function ultimoEstado(): Estado | null {
  try {
    const salvo = JSON.parse(localStorage.getItem("gms-estado") ?? "null");
    if (salvo?.ok && Array.isArray(salvo.jogos)) return { ...salvo, atualizando: true };
  } catch { /* O painel também funciona sem armazenamento. */ }
  return null;
}

function Conteudo() {
  const [estado, setEstado] = useState<Estado | null>(ultimoEstado);
  const [manual, setManual] = useState(false);
  const pedido = useRef(0);
  const consultando = useRef(false);
  const [lista, setLista] = useState<{ id: string; itens: Versao[] }>();
  const [ocupado, setOcupado] = useState(false);

  const atualizar = async (forcar = false) => {
    const vez = ++pedido.current;
    consultando.current = true;
    setManual(forcar);
    try {
      const novo = await lerEstado(forcar);
      if (vez !== pedido.current) return;
      setEstado(novo);
      if (novo.ok && !novo.atualizando && novo.jogos && !novo.jogos.some(j => j.situacao === "EsperandoInternet" || j.ocupado)) {
        // Guardar só o que a lista exibe, sem conta da nuvem, avisos ou caminhos.
        const jogos = novo.jogos.map(({ id, nome, situacao, cor, texto, ultimo }) =>
          ({ id, nome, situacao, cor, texto, ultimo }));
        try { localStorage.setItem("gms-estado", JSON.stringify({ ok: true, jogos })); } catch { /* Sem espaço. */ }
      }
    } catch {
      if (vez === pedido.current) setEstado({ ok: false, erro: "desligado" });
    } finally {
      if (vez === pedido.current) { consultando.current = false; setManual(false); }
    }
  };
  useEffect(() => {
    atualizar();
    const i = setInterval(() => { if (!consultando.current) atualizar(); }, 5000);
    return () => { clearInterval(i); pedido.current++; };
  }, []);

  const fazer = async (f: () => Promise<Resposta>) => {
    setOcupado(true);
    try { avisar(await f()); } finally { setOcupado(false); atualizar(); }
  };

  if (estado && !estado.ok) {
    const msg = estado.erro === "sem-token" ? t("semToken") : estado.erro === "token" ? t("token") : t("desligado");
    return <PanelSection title="GameModeSync"><PanelSectionRow><Field description={msg} /></PanelSectionRow></PanelSection>;
  }

  const seg = estado?.proximo ?? 0;
  const auto = !estado?.automatico ? t("desligadoAuto") : estado?.rodando ? t("sincronizando") : `${t("proximo")} ${Math.floor(seg / 60)} min ${seg % 60} s`;
  return (
    <>
      {estado?.jogos?.filter(j => aberto?.ids.includes(j.id)).map(j =>
        <PanelSection key={j.id} title={t("agora") + ": " + (aberto?.nome || j.nome)}>
          <PanelSectionRow><Field label={j.nome} description={<span style={{color: CORES[j.cor]}}>● {j.texto}</span>} /></PanelSectionRow>
          <PanelSectionRow><ButtonItem layout="below" disabled={ocupado} onClick={() => fazer(() => sincronizar(j.id))}>{t("este")}</ButtonItem></PanelSectionRow>
        </PanelSection>)}
      <PanelSection title="GameModeSync">
        <PanelSectionRow>
          <ButtonItem layout="below" disabled={ocupado || manual} onClick={() => atualizar(true)}
            description={manual || !estado || estado.atualizando ? t("carregando") : t("idade").replace("{s}", String(estado.atualizadoHa ?? 0))}>
            ⟳ {t("atualizar")}
          </ButtonItem>
        </PanelSectionRow>
        <PanelSectionRow><Field label={estado?.aparelho ?? "…"} description={estado?.nuvem ?? ""} /></PanelSectionRow>
        <PanelSectionRow><ButtonItem layout="below" disabled={ocupado || estado?.baixarAoAbrir === undefined} onClick={() => fazer(() => configurar(!estado?.baixarAoAbrir))}>{estado?.baixarAoAbrir ? "✓ " : "○ "}{t("abrir")}</ButtonItem></PanelSectionRow>
        <PanelSectionRow><Field label={t("automatico")} description={auto} /></PanelSectionRow>
        <PanelSectionRow><ButtonItem layout="below" disabled={ocupado} onClick={() => fazer(() => pendentes("enviar"))}>⬆ {t("enviar")}</ButtonItem></PanelSectionRow>
        <PanelSectionRow><ButtonItem layout="below" disabled={ocupado} onClick={() => fazer(() => pendentes("baixar"))}>⬇ {t("baixar")}</ButtonItem></PanelSectionRow>
        <PanelSectionRow><ButtonItem layout="below" disabled={ocupado} onClick={() => fazer(() => sincronizar(""))}>⟳ {t("tudo")}</ButtonItem></PanelSectionRow>
      </PanelSection>
      <PanelSection title={t("jogos")}>
        {(estado?.jogos ?? []).length === 0 && <PanelSectionRow><Field description={t("nenhum")} /></PanelSectionRow>}
        {(estado?.jogos ?? []).map((j) => (
          <PanelSectionRow key={j.id}>
            <Field
              label={j.nome}
              description={
                <span>
                  <span style={{ color: CORES[j.cor] ?? CORES.cinza, fontWeight: 600 }}>● {j.texto}</span>
                  {j.ultimo ? <><br /><span style={{ opacity: 0.7 }}>{j.ultimo}</span></> : null}
                </span>
              }
              bottomSeparator="none"
            />
            <ButtonItem layout="below" disabled={ocupado} onClick={async () => {
              if (lista?.id === j.id) { setLista(undefined); return; }
              setOcupado(true);
              try {
                const r = await versoes(j.id);
                if (r.ok) setLista({ id: j.id, itens: r.versoes ?? [] }); else avisar(r);
              } catch { avisar({ok:false}); } finally { setOcupado(false); }
            }}>{t("antigas")}</ButtonItem>
            {lista?.id === j.id && (lista.itens.length ? lista.itens.map(v =>
              <ButtonItem key={v.numero} layout="below" disabled={ocupado} onClick={() =>
                perguntar(j.nome + " · v" + v.numero, t("confirmar"), () => {
                  setLista(undefined); void fazer(() => voltar(j.id,v.numero));
                })}>
                {v.paraSempre ? "★ " : ""}v{v.numero} · {new Date(v.data).toLocaleString()} · {v.aparelho}
              </ButtonItem>) : <Field description={t("vazio")} />)}
            {j.perfis?.map(p => <ButtonItem key={p.id} layout="below" disabled={ocupado} onClick={() =>
              perguntar(p.nome,t("confirmar"),() => fazer(async () => {
                const r=await perfil(j.id,p.id);
                if (r.ok && aberto) aberto.ids=aberto.ids.map(id=>id===j.id?p.id:id);
                return r;
              }))}>{t("trocar")} · {p.nome}</ButtonItem>)}
            {j.situacao === "Conflito" || j.situacao === "Estranho" ? (
              <>
                <ButtonItem layout="below" disabled={ocupado} onClick={() => perguntar(j.nome, t("confDeck"), () => fazer(() => enviar(j.id)))}>{t("ficarDeck")}</ButtonItem>
                <ButtonItem layout="below" disabled={ocupado} onClick={() => perguntar(j.nome, t("confNuvem"), () => fazer(() => baixar(j.id)))}>{t("ficarNuvem")}</ButtonItem>
              </>
            ) : (
              <ButtonItem layout="below" disabled={ocupado} onClick={() => fazer(() => sincronizar(j.id))}>{t("sincronizar")}</ButtonItem>
            )}
          </PanelSectionRow>
        ))}
      </PanelSection>
    </>
  );
}

export default definePlugin(() => {
  let visto = Date.now();
  const aviso = setInterval(async () => {
    try {
      const r = await reconexao();
      if (r.quando && r.quando > visto && r.enviados) {
        visto = r.quando;
        avisar({ok:true, mensagem: r.enviados + " " + t("reconectou")});
      }
    } catch { /* Serviço ainda indisponível. */ }
  }, 30000);
  const registro = window.SteamClient?.Apps?.RegisterForGameActionStart?.((_acao, appid, tipo) => {
    // a Steam manda "LaunchApp" ao apertar Jogar (outros valores: desinstalar, atualizar...)
    if (!/^(launch(app)?|run|play)$/i.test(tipo)) return;
    const app = window.appStore?.GetAppOverviewByAppID(Number(appid));
    const d = window.appDetailsStore?.GetAppDetails(Number(appid));
    const exe = [d?.strShortcutExe, d?.strShortcutLaunchOptions, d?.strLaunchOptions].filter(Boolean).join(" ");
    const atual = aberto = { appid: String(appid), nome: app?.display_name ?? "", ids: [] as string[] };
    void abrindo(String(appid), app?.display_name ?? "", exe).then(r => {
      if (aberto === atual) atual.ids = r.jogos ?? [];
      if (r.baixados?.length) avisar({ ok: true, mensagem: t("recebido") + " • " + r.baixados.join(", ") });
      for (const mensagem of r.avisos ?? []) avisar({ ok: false, mensagem });
    }).catch(() => avisar({ ok: false, mensagem: t("desligado") }));
  });
  return ({
  name: "GameModeSync",
  titleView: <div className={staticClasses.Title}>GameModeSync</div>,
  content: <Conteudo />,
  icon: <FaSync />,
  onDismount() { clearInterval(aviso); registro?.unregister(); },
  });
});
