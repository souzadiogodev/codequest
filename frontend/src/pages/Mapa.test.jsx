import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import Mapa from "./Mapa.jsx";

vi.mock("../api/client.js", () => ({ api: { mapa: vi.fn() } }));

import { api } from "../api/client.js";

let proximoId = 1;
const conceito = (nome, situacao, revisarEm, extra = {}) => ({
  id: proximoId++, nome, situacao, entendeu: "", faltou: "", revisarEm, ...extra,
});
const modulo = (nome, conceitos, extra = {}) => ({
  id: proximoId++, nome, ordem: 1, emFoco: false,
  domina: conceitos.filter((c) => c.situacao === "Domina").length,
  parcial: conceitos.filter((c) => c.situacao === "Parcial").length,
  naoPegou: conceitos.filter((c) => c.situacao === "NaoPegou").length,
  topicos: [{ id: proximoId++, nome: `Tópico de ${nome}`, prioridade: 1, estudadoEm: null, conceitos }],
  ...extra,
});

const revisarHoje = async () => within(await screen.findByRole("region", { name: "Revisar hoje" }));

beforeEach(() => {
  vi.clearAllMocks();
  // 22h de 10/01 em São Paulo; em UTC já é dia 11.
  vi.useFakeTimers({ now: new Date("2027-01-11T01:00:00Z"), toFake: ["Date"] });
});
afterEach(() => vi.useRealTimers());

describe("Mapa vazio", () => {
  it("explica como começar e ainda mostra a trilha", async () => {
    api.mapa.mockResolvedValue([modulo("SQL", [])]);
    render(<Mapa />);

    expect(await screen.findByText(/bora estudar/)).toBeInTheDocument();
    expect(screen.getByText("SQL")).toBeInTheDocument();
    expect(screen.queryByText("Revisar hoje")).not.toBeInTheDocument();
  });

  it("mostra o erro da API em vez do estado vazio", async () => {
    api.mapa.mockRejectedValue(new Error("Servidor fora do ar"));
    render(<Mapa />);

    expect(await screen.findByText("Servidor fora do ar")).toBeInTheDocument();
    expect(screen.queryByText(/bora estudar/)).not.toBeInTheDocument();
  });
});

describe("Mapa preenchido", () => {
  it("conta por situação com texto, não só cor, e marca o foco", async () => {
    api.mapa.mockResolvedValue([
      modulo("SQL", [
        conceito("a", "Domina", "2027-02-01"),
        conceito("b", "Parcial", "2027-02-01"),
        conceito("c", "Parcial", "2027-02-01"),
      ], { emFoco: true }),
    ]);
    render(<Mapa />);

    const cabecalho = within((await screen.findByText("SQL")).closest("summary"));
    expect(cabecalho.getByText("Domina: 1")).toBeInTheDocument();
    expect(cabecalho.getByText("Parcial: 2")).toBeInTheDocument();
    expect(cabecalho.getByText("Não pegou: 0")).toBeInTheDocument();
    expect(cabecalho.getByText("Em foco")).toBeInTheDocument();
  });

  it("ao abrir o módulo, mostra o que entendeu, o que faltou e a revisão", async () => {
    api.mapa.mockResolvedValue([
      modulo("SQL", [
        conceito("ROLLBACK no CATCH", "NaoPegou", "2027-02-05", { entendeu: "abre transação", faltou: "desfaz tudo" }),
      ]),
    ]);
    render(<Mapa />);
    const titulo = await screen.findByText("SQL");
    expect(screen.getByText("ROLLBACK no CATCH")).not.toBeVisible();

    await userEvent.click(titulo);

    expect(screen.getByText("ROLLBACK no CATCH")).toBeVisible();
    expect(screen.getByText("abre transação")).toBeVisible();
    expect(screen.getByText("desfaz tudo")).toBeVisible();
    expect(screen.getByText("Revisar em 05/02/2027")).toBeVisible();
  });

  it("revisar hoje: as 3 mais atrasadas, pelo dia de São Paulo, e o resto só contado", async () => {
    api.mapa.mockResolvedValue([
      modulo("A", [conceito("de hoje", "Parcial", "2027-01-10"), conceito("de amanhã", "Parcial", "2027-01-11")]),
      modulo("B", [
        conceito("dia 3", "NaoPegou", "2027-01-03"),
        conceito("dia 1", "NaoPegou", "2027-01-01"),
        conceito("dia 2", "NaoPegou", "2027-01-02"),
      ]),
    ]);
    render(<Mapa />);

    const secao = await revisarHoje();
    expect(secao.getAllByText(/^(dia|de) /).map((e) => e.textContent)).toEqual(["dia 1", "dia 2", "dia 3"]);
    expect(secao.getAllByText("B / Tópico de B")).toHaveLength(3);
    expect(secao.getByText(/Mais 1 revisão pendente/)).toBeInTheDocument(); // "de hoje" conta, "de amanhã" não
  });

  it("avisa quando não há revisão vencida", async () => {
    api.mapa.mockResolvedValue([modulo("A", [conceito("x", "Domina", "2027-02-01")])]);
    render(<Mapa />);

    expect((await revisarHoje()).getByText("Nada para revisar hoje.")).toBeInTheDocument();
  });
});
