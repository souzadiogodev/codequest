import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import RadarChart from "./RadarChart.jsx";

const eixos = (n) => Array.from({ length: n }, (_, i) => ({ modulo: `Módulo de nome bem comprido ${i + 1}`, nivelMedio: i * 5 }));

describe("RadarChart", () => {
  it("numera os eixos e deixa nome e nível na lista, para os nomes não se sobreporem", () => {
    render(<RadarChart eixos={eixos(13)} />);

    const grafico = screen.getByRole("img", { name: "Radar de habilidades por módulo" });
    expect([...grafico.querySelectorAll("text")].map((t) => t.textContent)).toEqual(
      Array.from({ length: 13 }, (_, i) => String(i + 1))
    );
    const itens = screen.getAllByRole("listitem");
    expect(itens).toHaveLength(13);
    expect(within(itens[12]).getByText("Módulo de nome bem comprido 13")).toBeInTheDocument();
    expect(within(itens[12]).getByText("60")).toBeInTheDocument();
  });

  it("pede mais módulos quando não dá para formar o radar", () => {
    render(<RadarChart eixos={eixos(2)} />);
    expect(screen.getByText(/pelo menos 3 módulos/)).toBeInTheDocument();
  });
});
