import { useEffect, useState } from "react";
import { api } from "../api/client.js";
import Carregando from "../components/Carregando.jsx";
import EstadoVazio from "../components/EstadoVazio.jsx";
import {
  IconCheckCircle,
  IconChevronRight,
  IconClock,
  IconMap,
  IconStar,
  IconTarget,
  IconXCircle,
} from "../components/icons.jsx";

// Ícone e texto junto da cor: a situação não pode depender só de cor.
const SITUACOES = {
  Domina: { texto: "Domina", Icon: IconCheckCircle, badge: "badge-success" },
  Parcial: { texto: "Parcial", Icon: IconClock, badge: "badge-gold" },
  NaoPegou: { texto: "Não pegou", Icon: IconXCircle, badge: "badge-danger" },
};

// Mesmo teto do professor (MapaService.MaxRevisoesPorDia): voltar de uma pausa não vira fila enorme.
const MAX_REVISOES = 3;

// "AAAA-MM-DD" de hoje em São Paulo, o mesmo dia que o backend usa. O sueco já escreve nesse formato.
const hojeEmSaoPaulo = () =>
  new Intl.DateTimeFormat("sv-SE", { timeZone: "America/Sao_Paulo" }).format(new Date());

// Sem new Date(): "2027-01-05" viraria meia-noite UTC, dia 4 no Brasil.
const formatarDia = (dia) => dia.split("-").reverse().join("/");

function revisoesVencidas(modulos, hoje) {
  return modulos
    .flatMap((m) => m.topicos.flatMap((t) => t.conceitos.map((c) => ({ ...c, modulo: m.nome, topico: t.nome }))))
    .filter((c) => c.revisarEm && c.revisarEm <= hoje)
    .sort((a, b) => a.revisarEm.localeCompare(b.revisarEm) || a.id - b.id);
}

// Mapa do conhecimento: o que foi mostrado em cada conceito, por módulo e tópico. Só leitura,
// porque quem registra é o Claude durante a conversa de estudo.
export default function Mapa() {
  const [modulos, setModulos] = useState(null);
  const [erro, setErro] = useState(null);

  useEffect(() => {
    api
      .mapa()
      .then(setModulos)
      .catch((err) => setErro(err.message));
  }, []);

  const vazio = modulos?.every((m) => m.topicos.every((t) => t.conceitos.length === 0));

  return (
    <div className="page">
      <div className="page-header">
        <div>
          <h1>Mapa do conhecimento</h1>
          <p>O que você já mostrou saber de cada conceito, registrado nas conversas com o Claude.</p>
        </div>
      </div>

      {erro && <p className="erro">{erro}</p>}
      {!modulos && !erro && <Carregando />}
      {modulos && (
        <>
          {vazio ? <ComoComecar /> : <RevisarHoje modulos={modulos} />}
          <h2 className="section-title">Módulos</h2>
          {modulos.map((m) => (
            <Modulo key={m.id} modulo={m} />
          ))}
        </>
      )}
    </div>
  );
}

function ComoComecar() {
  return (
    <EstadoVazio icon={IconMap}>
      <strong>Seu mapa ainda está vazio.</strong>
      <p>
        Abra uma conversa com o Claude e diga “bora estudar”. A cada conceito que você explicar ou resolver, ele registra
        aqui o que você entendeu, o que faltou e quando revisar.
      </p>
    </EstadoVazio>
  );
}

function RevisarHoje({ modulos }) {
  const vencidas = revisoesVencidas(modulos, hojeEmSaoPaulo());
  const restantes = vencidas.length - MAX_REVISOES;

  return (
    <section className="card mapa-revisar" aria-labelledby="revisar-hoje">
      <h2 id="revisar-hoje" className="section-title" style={{ marginTop: 0 }}>
        <IconTarget size={16} /> Revisar hoje
      </h2>
      {vencidas.length === 0 ? (
        <p className="muted">Nada para revisar hoje.</p>
      ) : (
        <ul className="mapa-lista">
          {vencidas.slice(0, MAX_REVISOES).map((c) => (
            <Conceito key={c.id} conceito={c} origem={`${c.modulo} / ${c.topico}`} />
          ))}
        </ul>
      )}
      {restantes > 0 && (
        <p className="muted">
          {restantes === 1 ? "Mais 1 revisão pendente" : `Mais ${restantes} revisões pendentes`}, para os próximos dias.
        </p>
      )}
    </section>
  );
}

function Modulo({ modulo }) {
  return (
    <details className="card card-tight mapa-modulo">
      <summary>
        <IconChevronRight size={18} className="mapa-seta" />
        <strong>{modulo.nome}</strong>
        {modulo.emFoco && (
          <span className="badge badge-primary">
            <IconStar filled /> Em foco
          </span>
        )}
        <span className="mapa-contagem">
          <Situacao tipo="Domina" quantidade={modulo.domina} />
          <Situacao tipo="Parcial" quantidade={modulo.parcial} />
          <Situacao tipo="NaoPegou" quantidade={modulo.naoPegou} />
        </span>
      </summary>
      <ul className="mapa-topicos">
        {modulo.topicos.map((t) => (
          <li key={t.id}>
            <div className="rotulo-e-icone">
              <span>{t.nome}</span>
              {t.estudadoEm && <span className="badge badge-neutro">Concluído</span>}
            </div>
            {t.conceitos.length === 0 ? (
              <p className="muted">Nenhum conceito registrado.</p>
            ) : (
              <ul className="mapa-lista">
                {t.conceitos.map((c) => (
                  <Conceito key={c.id} conceito={c} />
                ))}
              </ul>
            )}
          </li>
        ))}
      </ul>
    </details>
  );
}

function Situacao({ tipo, quantidade }) {
  const { texto, Icon, badge } = SITUACOES[tipo];
  // Zero fica neutro para o olho ir ao que tem conteúdo.
  return (
    <span className={`badge ${quantidade === 0 ? "badge-neutro" : badge}`}>
      <Icon /> {texto}
      {quantidade !== undefined && `: ${quantidade}`}
    </span>
  );
}

function Conceito({ conceito, origem }) {
  return (
    <li className="mapa-conceito">
      <div className="mapa-conceito-topo">
        <strong>{conceito.nome}</strong>
        <Situacao tipo={conceito.situacao} />
      </div>
      {origem && <p className="muted">{origem}</p>}
      {conceito.entendeu && (
        <p>
          <b>Entendeu:</b> {conceito.entendeu}
        </p>
      )}
      {conceito.faltou && (
        <p>
          <b>Faltou:</b> {conceito.faltou}
        </p>
      )}
      {conceito.revisarEm && <p className="muted">Revisar em {formatarDia(conceito.revisarEm)}</p>}
    </li>
  );
}
