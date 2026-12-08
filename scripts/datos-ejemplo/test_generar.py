#!/usr/bin/env python3
"""Pruebas del generador de datos de ejemplo (#466). Solo usan la biblioteca estándar.

Uso:  python3 -m unittest discover -s scripts/datos-ejemplo
"""

from __future__ import annotations

import contextlib
import importlib.util
import io
import re
import sys
import tempfile
import unittest
from collections import Counter, defaultdict
from itertools import combinations
from pathlib import Path

sys.dont_write_bytecode = True
CARPETA = Path(__file__).resolve().parent


def cargar_generador():
    """Importa generar.py desde cero, para que cada carga parta de la semilla."""
    spec = importlib.util.spec_from_file_location("generar", CARPETA / "generar.py")
    assert spec is not None and spec.loader is not None
    modulo = importlib.util.module_from_spec(spec)
    sys.modules["generar"] = modulo
    spec.loader.exec_module(modulo)
    return modulo


def pearson(xs: list[float], ys: list[float]) -> float | None:
    """Correlación de Pearson, o None si no se puede calcular."""
    if len(xs) < 2:
        return None
    mx, my = sum(xs) / len(xs), sum(ys) / len(ys)
    vx = sum((x - mx) ** 2 for x in xs)
    vy = sum((y - my) ** 2 for y in ys)
    if vx < 1e-12 or vy < 1e-12:
        return None
    return sum((x - mx) * (y - my) for x, y in zip(xs, ys)) / (vx * vy) ** 0.5


def rangos(valores: list[float]) -> list[float]:
    """Rangos con rango promedio en los empates, como la consulta 6a."""
    return [sum(o < v for o in valores) + 1 + (sum(o == v for o in valores) - 1) / 2 for v in valores]


class Base(unittest.TestCase):
    """Genera los datos una sola vez y los comparte entre las pruebas."""

    @classmethod
    def setUpClass(cls):
        g = cls.g = cargar_generador()
        cls.banco = g.construir_banco()
        cls.pacientes = g.construir_pacientes()
        cls.menus = g.construir_menus(cls.banco)
        flujo = g.construir_flujo(cls.menus, cls.pacientes)
        g.verificar(cls.banco, cls.pacientes, cls.menus, *flujo)
        cls.asignaciones, cls.servicios, cls.consumos, cls.valoraciones, cls.revalorizaciones = flujo
        cls.por_nombre = {i.nombre: i for i in cls.banco}
        cls.dietas_con_menus = g.DIETAS[:7]

    def finales(self, dieta):
        return [m for m in self.menus if m.dieta is dieta and m.estado == "aprobado"]

    def correlacion(self, dieta, desde=None, hasta=None) -> float | None:
        """La consulta 6a: Spearman entre el nivel calórico medio del menú y su resultado medio."""
        ultima = {}
        for v in sorted(self.valoraciones, key=lambda v: v.fecha):
            if v.menu.dieta is dieta and (desde is None or v.fecha >= desde) and (hasta is None or v.fecha < hasta):
                ultima[(v.menu.n, v.paciente.n)] = v
        por_menu = defaultdict(list)
        for v in ultima.values():
            por_menu[v.menu].append(v.valor)
        xs = [sum(self.g.RANGO_NIVEL[i.nivel] for i in m.items) / len(m.items) for m in por_menu]
        ys = [sum(r) / len(r) for r in por_menu.values()]
        return pearson(rangos(xs), rangos(ys))


class ComposicionDeLosPlatos(Base):
    def ingredientes(self, plato: str) -> set[str]:
        return {a.nombre for a, _ in self.por_nombre[plato].composicion}

    def test_los_batidos_llevan_leche(self):
        for plato in [i for i in self.banco if i.clase == "Plato" and i.nombre.startswith("Batido")]:
            self.assertTrue(any(n.startswith("Leche") for n in self.ingredientes(plato.nombre)), plato.nombre)

    def test_la_yuca_con_mojo_lleva_el_mojo(self):
        self.assertLessEqual({"Yuca", "Ajo", "Aceite vegetal"}, self.ingredientes("Yuca con mojo"))

    def test_lo_que_nombran_el_plato_o_sus_pasos_esta_en_la_composicion(self):
        exige = {r"\bajo\b": ("Ajo",), r"\bmojo\b": ("Ajo",), r"\blim[oó]n": ("Limón",),
                 r"\bali[ñn]ar": ("Aceite vegetal", "Limón"), r"\bleche\b": ("Leche",),
                 r"\bat[uú]n\b": ("Atún",), r"\btomate\b": ("Tomate",), r"\bcalabaza\b": ("Calabaza",)}
        for plato in [i for i in self.banco if i.clase == "Plato"]:
            texto = " ".join([plato.nombre] + [p for p, _ in plato.pasos]).lower()
            for patron, validos in exige.items():
                if re.search(patron, texto):
                    self.assertTrue(any(n.startswith(validos) for n in self.ingredientes(plato.nombre)),
                                    f"{plato.nombre}: menciona {patron} y no lo lleva")

    def test_sigue_habiendo_platos_de_un_solo_ingrediente(self):
        self.assertTrue(any(i.clase == "Plato" and len(i.composicion) == 1 for i in self.banco))

    def test_los_condimentos_no_se_sirven_solos_en_un_menu(self):
        servidos = {i.nombre for m in self.menus for i in m.items}
        self.assertFalse(servidos & {"Ajo", "Aceite vegetal", "Limón"})

    def test_las_fichas_coinciden_con_la_composicion(self):
        for plato in [i for i in self.banco if i.clase == "Plato"]:
            ficha = self.g.ficha(plato, self.g.CORTE)
            if ficha:
                self.assertEqual([x["alimentoId"] for x in ficha["ingredientes"]],
                                 [a.id for a, _ in plato.composicion], plato.nombre)


class ReportesVariados(Base):
    def test_1_menus_automaticos_distintos_por_dieta(self):
        automaticos, proporciones = [], []
        for d in self.dietas_con_menus:
            propios = [m for m in self.menus if m.dieta is d]
            automaticos.append(sum(m.automatico for m in propios))
            proporciones.append(automaticos[-1] / len(propios))
        self.assertGreaterEqual(len(set(automaticos)), 5, automaticos)
        self.assertGreaterEqual(max(proporciones) - min(proporciones), 0.4, proporciones)

    def test_2_alimentos_mas_usados_distintos_y_con_un_orden_claro(self):
        tops = []
        for d in self.dietas_con_menus:
            usos = Counter(i.nombre for m in self.finales(d) for i in m.items)
            orden = [c for _, c in usos.most_common(10)]
            self.assertGreaterEqual(orden[0] - orden[-1], 2, f"{d.nombre}: {orden}")
            tops.append(frozenset(n for n, _ in usos.most_common(5)))
        for a, b in combinations(tops, 2):
            self.assertNotEqual(a, b)

    def test_3_cada_revisor_tiene_una_proporcion_distinta(self):
        dictamenes = defaultdict(Counter)
        for m in self.menus:
            if m.revisor is not None:
                dictamenes[m.revisor][m.estado] += 1
        self.assertGreaterEqual(len(dictamenes), 3)
        totales, tasas = [], []
        for c in dictamenes.values():
            self.assertGreater(c["rechazado"], 0, dict(dictamenes))
            self.assertGreater(c["aprobado"], 0)
            totales.append(c["aprobado"] + c["rechazado"])
            tasas.append(c["rechazado"] / totales[-1])
        self.assertEqual(len(set(totales)), len(totales), totales)
        for a, b in combinations(tasas, 2):
            self.assertGreaterEqual(abs(a - b), 0.10, tasas)

    def test_4_el_desempeno_cambia_mucho_de_un_menu_a_otro(self):
        por_menu = defaultdict(list)
        for menu, _, _, _, acepta in self.consumos:
            por_menu[menu.n].append(acepta)
        tasas = [sum(c) / len(c) for c in por_menu.values() if len(c) >= 10]
        self.assertGreaterEqual(max(tasas) - min(tasas), 0.40)

    def test_5_las_dietas_reparten_los_grupos_de_forma_distinta(self):
        repartos = []
        for d in self.dietas_con_menus:
            usos = Counter(i.grupo for m in self.finales(d) for i in m.items)
            repartos.append(tuple(round(usos[g] / sum(usos.values()), 2) for g in self.g.GRUPOS))
        self.assertEqual(len(set(repartos)), len(repartos), repartos)

    def test_6_hay_valoraciones_en_todos_los_resultados(self):
        cuenta = Counter(v.valor for v in self.valoraciones)
        for valor in range(1, 6):
            self.assertGreaterEqual(cuenta[valor], 5, dict(cuenta))

    def test_6_los_datos_cubren_al_menos_siete_meses(self):
        for nombre, fechas in (("menús", [m.fecha for m in self.menus]),
                               ("consumos", [f for _, _, f, _, _ in self.consumos]),
                               ("valoraciones", [v.fecha for v in self.valoraciones])):
            meses = Counter(f.month for f in fechas)
            self.assertGreaterEqual(len(meses), 7, f"{nombre}: {sorted(meses.items())}")
            self.assertLessEqual(max(meses.values()) / sum(meses.values()), 0.30, f"{nombre}: {sorted(meses.items())}")

    def test_6a_la_correlacion_cambia_segun_el_periodo(self):
        corte = self.g.CAMBIO_DE_PERIODO
        cambian = 0
        for d in self.dietas_con_menus:
            antes, despues = self.correlacion(d, hasta=corte), self.correlacion(d, desde=corte)
            if antes is not None and despues is not None and abs(antes - despues) >= 0.25:
                cambian += 1
        self.assertGreaterEqual(cambian, 3)

    def test_6b_los_items_poco_aceptados_encabezan_los_rechazos(self):
        por_item = defaultdict(list)
        for _, _, _, item, acepta in self.consumos:
            por_item[item.nombre].append(not acepta)
        orden = sorted((n for n, r in por_item.items() if len(r) >= 5),
                       key=lambda n: sum(por_item[n]) / len(por_item[n]), reverse=True)
        self.assertGreaterEqual(len(set(orden[:6]) & self.g.POCO_ACEPTADOS), 3, orden[:6])

    def test_6c_hay_revalorizados_por_encima_y_por_debajo_de_su_sala(self):
        diferencias = []
        for r in [r for r in self.revalorizaciones if r.generada]:
            paciente, dieta = r.revisada.paciente, r.revisada.menu.dieta
            otros = [v.valor for v in self.valoraciones if v.paciente is not paciente
                     and v.paciente.sala == paciente.sala and v.menu.dieta is dieta]
            if otros:
                diferencias.append(r.generada.valor - sum(otros) / len(otros))
        self.assertGreaterEqual(sum(d > 0.5 for d in diferencias), 2, diferencias)
        self.assertGreaterEqual(sum(d < -0.5 for d in diferencias), 2, diferencias)
        self.assertTrue(any(r.generada is None for r in self.revalorizaciones))


class CasosHechosAProposito(Base):
    def test_la_dieta_de_transicion_sigue_sin_menus(self):
        self.assertFalse([m for m in self.menus if m.dieta.n == 8])
        self.assertIsNone(self.correlacion(self.g.DIETAS[7]))

    def test_la_correlacion_tiene_signos_distintos_segun_la_dieta(self):
        coeficientes: dict[int, float] = {}
        for d in self.dietas_con_menus:
            valor = self.correlacion(d)
            assert valor is not None, d.nombre
            coeficientes[d.n] = valor
        self.assertGreaterEqual(coeficientes[3], 0.4, coeficientes)
        self.assertLessEqual(coeficientes[5], -0.4, coeficientes)
        self.assertLessEqual(coeficientes[6], -0.4, coeficientes)
        self.assertTrue(any(abs(c) < 0.35 for c in coeficientes.values()), coeficientes)

    def test_hay_menus_manuales_que_incumplen_sus_parametros(self):
        manuales = [m for m in self.menus if not m.automatico]
        self.assertTrue(any(len(m.items) < m.cantidad for m in manuales))
        self.assertTrue(any(i.tipo not in m.distribucion for m in manuales for i in m.items))
        self.assertTrue(any(i.grupo in m.dieta.restringidos and m.estado == "rechazado"
                            for m in manuales for i in m.items))

    def test_los_menus_respetan_las_restricciones_de_su_dieta(self):
        for m in self.menus:
            if m.automatico or m.estado == "aprobado":
                for i in m.items:
                    self.assertTrue(self.g.compatible(i, m.dieta), f"menú {m.n}: {i.nombre}")

    def test_cada_rechazo_tiene_su_reemplazo(self):
        reemplazados = {m.origen.n for m in self.menus if m.origen}
        self.assertEqual(reemplazados, {m.n for m in self.menus if m.estado == "rechazado"})
        self.assertTrue(any(m.estado == "pendiente" for m in self.menus))


class UsuariosDeDemostracion(Base):
    """Los usuarios que citan el README y las pruebas E2E siguen sirviendo para lo que se dice de ellos."""

    def paciente(self, nombre: str):
        return next(p for p in self.pacientes if p.nombre.startswith(nombre + " "))

    def test_gabriela_tiene_menus_y_una_valoracion_que_revalorizar(self):
        p = self.paciente("Gabriela Delgado")
        self.assertEqual(p.nombre, "Gabriela Delgado Gutiérrez")
        self.assertTrue([m for m, q in self.asignaciones if q is p and len(m.items) >= 2])
        propias = [v for v in self.valoraciones if v.paciente is p]
        self.assertTrue(set(propias) - {r.revisada for r in self.revalorizaciones})

    def test_miguel_pidio_dos_revalorizaciones(self):
        p = self.paciente("Miguel Ortiz")
        self.assertGreaterEqual(sum(r.revisada.paciente is p for r in self.revalorizaciones), 2)

    def test_lourdes_tiene_dos_dietas_e_isabel_ninguna(self):
        self.assertEqual(len(self.paciente("Lourdes Ramos").dietas), 2)
        self.assertEqual(self.paciente("Isabel Ramírez").dietas, [])


class ArchivosGenerados(Base):
    @classmethod
    def setUpClass(cls):
        super().setUpClass()
        cls.readme = (CARPETA / "README.md").read_text(encoding="utf-8")

    def test_estan_regenerados_y_el_generador_es_determinista(self):
        with tempfile.TemporaryDirectory() as destino:
            g = cargar_generador()
            g.CARPETA = Path(destino)
            with contextlib.redirect_stdout(io.StringIO()):
                g.main()
            for nombre in ("datos-ejemplo.sql", "fichas-nutricionales.js"):
                self.assertEqual((Path(destino) / nombre).read_text(encoding="utf-8"),
                                 (CARPETA / nombre).read_text(encoding="utf-8"), nombre)

    def test_el_readme_da_las_cantidades_reales(self):
        esperado = {"Alimentos": sum(i.clase == "Alimento" for i in self.banco),
                    "Platos": sum(i.clase == "Plato" for i in self.banco),
                    "Menús": len(self.menus), "Asignaciones": len(self.asignaciones),
                    "Servicios": len(self.servicios), "Consumos": len(self.consumos),
                    "Valoraciones": len(self.valoraciones), "Revalorizaciones": len(self.revalorizaciones),
                    "Fichas (MongoDB)": sum(self.g.ficha(i, self.g.CORTE) is not None for i in self.banco)}
        for entidad, cantidad in esperado.items():
            self.assertRegex(self.readme, rf"\| {re.escape(entidad)} \| {cantidad} \|")

    def test_el_readme_indica_el_menu_con_mas_consumos(self):
        menu = Counter(m for m, *_ in self.consumos).most_common(1)[0][0]
        self.assertIn(f"consulta_4_desempeno_ante_un_menu('{menu.id}')", self.readme)

    def test_el_readme_dice_que_parametros_usar_en_cada_reporte(self):
        self.assertIn("## Qué parámetros usar en cada reporte", self.readme)
        seccion = self.readme.split("## Qué parámetros usar en cada reporte")[1].split("\n## ")[0]
        for n in range(1, 7):
            self.assertRegex(seccion, rf"\*\*Reporte {n}\b")


if __name__ == "__main__":
    unittest.main()
