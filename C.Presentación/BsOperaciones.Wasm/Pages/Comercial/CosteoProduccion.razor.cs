using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using MudBlazor;
using Modelo.Comercial;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MediatR;
using BsOperaciones.Application.Features.Comercial.Queries;
using BsOperaciones.Application.Features.Comercial.Commands;

namespace BsOperaciones.Pages.Comercial
{
    public partial class CosteoProduccion : ComponentBase
    {
        [Inject] private ISnackbar Snackbar { get; set; } = default!;
        [Inject] private ISender Mediator { get; set; } = default!;
        [Inject] private IJSRuntime JS { get; set; } = default!;
        [Inject] private NavigationManager NavManager { get; set; } = default!;

        private Guid? editingQuoteId;
        private string? editingNumeroCotizacion;
        private CotizacionProduccionDetalle? editingSkuItem;
        private string? editingOriginalSkuName;

        private bool isPrinting = false;
        private bool showExcelPanel = false;
        private HashSet<Cotizacion> expandedQuotes = new HashSet<Cotizacion>();
        private Dictionary<Guid, HashSet<CotizacionProduccionDetalle>> selectedSkusForPrint = new Dictionary<Guid, HashSet<CotizacionProduccionDetalle>>();

        private string cliente = "";
        private string skuNombre = "";
        private int produccionDiaria = 1000;
        private int cantidadTrabajadores = 8;
        private decimal diasOperativosMes = 26.00m;
        private decimal turnosAsignadosMes = 26.00m;
        private string manualTurno = "Diurno";
        private bool isTarifaManualOverride = false;
        private HashSet<string> manualOverrideSkus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        protected int activeTabIndex = 0;
        protected void SetActiveTab(int index)
        {
            activeTabIndex = index;
            StateHasChanged();
        }

        private decimal manoObraUnitaria = 1.5000m;
        private decimal mermaPorcentaje = 2.00m;
        private decimal utilidadPorcentaje = 35.00m;
        private decimal tarifaAcordada = 0.0000m;

        private Guid? selectedPersonnelQuoteId;
        private Cotizacion? selectedPersonnelQuote;
        private HashSet<Guid> selectedPersonnelQuoteIds = new HashSet<Guid>();
        private string selectedFilterEmpresa = "";

        private List<Cotizacion> SelectedPersonnelQuotes => personnelQuotes
            .Where(x => selectedPersonnelQuoteIds.Contains(x.Id) || (!selectedPersonnelQuoteIds.Any() && selectedPersonnelQuoteId == x.Id))
            .OrderBy(x => x.PersonalDetalle?.Turno)
            .ToList();

        private bool HasSelectedPersonnel => SelectedPersonnelQuotes.Any();

        private bool IsConsolidatedMultiShift => SelectedPersonnelQuotes.Count > 1;

        private decimal EffectivePersonnelCmt => HasSelectedPersonnel
            ? Math.Round(SelectedPersonnelQuotes.Average(q => q.CostoTotal), 2)
            : 0m;
        private List<string> importedProducts = new List<string>();
        private int currentProductIndex = -1;

        private List<CatalogoEpp> eppList = new List<CatalogoEpp>();
        private List<CatalogoViatico> viaticosList = new List<CatalogoViatico>();
        private List<CatalogoMaquinaria> machineryList = new List<CatalogoMaquinaria>();
        private List<CatalogoMaterial> materialesList = new List<CatalogoMaterial>();

        private List<Cotizacion> savedQuotes = new List<Cotizacion>();
        private List<Cotizacion> personnelQuotes = new List<Cotizacion>();

        private List<CotizacionProduccionDetalle> currentItems = new List<CotizacionProduccionDetalle>();
        private List<CotizacionMaterialDetalle> tempMaterialDetalles = new List<CotizacionMaterialDetalle>();
        private List<CotizacionMaquinariaDetalle> tempMaquinariaDetalles = new List<CotizacionMaquinariaDetalle>();

        // Maquinaria efectiva del SKU activo en el panel derecho (toma costo prorrateado directo del catálogo)
        private HashSet<int> selectedMachinery = new HashSet<int>();

        // Infraestructura de Bodega, Renta, Servicios y Logística del SKU activo
        private HashSet<int> selectedBodega = new HashSet<int>();

        // Materiales opcionales del SKU activo en el panel derecho
        private HashSet<int> selectedMateriales = new HashSet<int>();
        private Dictionary<int, decimal> customMaterialesCosts = new Dictionary<int, decimal>();
        private Dictionary<int, decimal> customMaterialesQuantities = new Dictionary<int, decimal>();

        private int? selectedMaterialToAdd;
        private int? selectedMachineryToAdd;
        private int? selectedBodegaToAdd;

        // Modelos para gestión de catálogos
        private CatalogoMaterial editingMaterial = new CatalogoMaterial();
        private CatalogoMaquinaria editingMachinery = new CatalogoMaquinaria();
        private CatalogoMaquinaria editingBodega = new CatalogoMaquinaria { TipoConcepto = "Bodega", Cantidad = 1, MesesProyeccion = 1, Personas = 2 };
        private decimal? bodegaCostoUsd;
        private decimal bodegaTipoCambio = 37.00m;
        private CatalogoEpp editingEpp = new CatalogoEpp();
        private CatalogoViatico editingViatico = new CatalogoViatico();

        private static bool IsBodegaConcept(string? tipo)
            => string.Equals(tipo, "Bodega", StringComparison.OrdinalIgnoreCase);

        private List<CatalogoMaquinaria> ProductionMachineryCatalog
            => machineryList.Where(x => !IsBodegaConcept(x.TipoConcepto)).ToList();

        private List<CatalogoMaquinaria> WarehouseLogisticsCatalog
            => machineryList.Where(x => IsBodegaConcept(x.TipoConcepto)).ToList();

        // Turno activo y horas del turno (Diurno: 8h, Mixto: 7.5h, Nocturno: 7h)
        private string CurrentTurnoNombre
        {
            get
            {
                var sel = SelectedPersonnelQuotes;
                if (sel.Count > 1)
                {
                    var names = sel.Select(q => q.PersonalDetalle?.Turno)
                                   .Where(t => !string.IsNullOrWhiteSpace(t))
                                   .Distinct(StringComparer.OrdinalIgnoreCase)
                                   .ToList();
                    return names.Any()
                        ? $"Mixto ({sel.Count} Turnos: {string.Join(" + ", names)})"
                        : $"Mixto ({sel.Count} Turnos Consolidado)";
                }
                return selectedPersonnelQuote?.PersonalDetalle?.Turno
                    ?? (string.IsNullOrWhiteSpace(manualTurno) ? "Diurno" : manualTurno);
            }
        }

        private decimal CurrentHorasTurno
        {
            get
            {
                var sel = SelectedPersonnelQuotes;
                if (sel.Any())
                {
                    return Math.Round(sel.Average(q =>
                        (q.PersonalDetalle?.HorasTurno ?? 0m) > 0m
                            ? q.PersonalDetalle!.HorasTurno
                            : CotizacionPersonalDetalle.GetDefaultHorasPorTurno(q.PersonalDetalle?.Turno)), 2);
                }
                return CotizacionPersonalDetalle.GetDefaultHorasPorTurno(CurrentTurnoNombre);
            }
        }

        private string CurrentHorasTurnoTexto => CurrentHorasTurno % 1m == 0m
            ? ((int)CurrentHorasTurno).ToString()
            : CurrentHorasTurno.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        private bool IsNightShift(string? turnoName)
        {
            if (string.IsNullOrWhiteSpace(turnoName)) return false;
            var t = turnoName.ToLowerInvariant();
            return t.Contains("noct") || t.Contains("noche");
        }

        private bool IsMixedShift(string? turnoName)
        {
            if (string.IsNullOrWhiteSpace(turnoName)) return false;
            return turnoName.ToLowerInvariant().Contains("mixt");
        }

        private string GetShiftIcon(string? turnoName)
        {
            if (IsNightShift(turnoName)) return "🌙";
            if (IsMixedShift(turnoName)) return "🌗";
            return "☀️";
        }

        private Color GetShiftColor(string? turnoName)
        {
            if (IsNightShift(turnoName)) return Color.Info;
            if (IsMixedShift(turnoName)) return Color.Warning;
            return Color.Success;
        }

        private void OnManualTurnoChanged(string val)
        {
            manualTurno = string.IsNullOrWhiteSpace(val) ? "Diurno" : val;
            SyncTarifaIfAuto();
            RecalculatePortfolioItems();
        }

        private decimal GetItemHorasTurno(CotizacionProduccionDetalle item)
        {
            if (item.PersonalCotizacionId.HasValue)
            {
                var pq = personnelQuotes.FirstOrDefault(x => x.Id == item.PersonalCotizacionId.Value);
                if (pq?.PersonalDetalle != null && pq.PersonalDetalle.HorasTurno > 0m)
                {
                    return pq.PersonalDetalle.HorasTurno;
                }
            }
            return CotizacionPersonalDetalle.GetDefaultHorasPorTurno(item.Turno);
        }

        private string GetQuoteTurnoHorasTexto(Cotizacion quote, string turnoName)
        {
            var det = GetQuoteDetailsList(quote).FirstOrDefault(x => string.Equals(x.Turno ?? "Diurno", turnoName, StringComparison.OrdinalIgnoreCase));
            decimal hrs = det != null ? GetItemHorasTurno(det) : CotizacionPersonalDetalle.GetDefaultHorasPorTurno(turnoName);
            return hrs % 1m == 0m
                ? ((int)hrs).ToString()
                : hrs.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        }

        private decimal GetItemBreakevenUnits(CotizacionProduccionDetalle item)
        {
            decimal mermaFactor = 1m + (item.MermaPorcentaje / 100m);
            decimal costoFijoTurnoConMerma = (item.ManoObraUnitaria + item.AmortizacionUnitaria + item.BodegaUnitaria) * item.ProduccionDiaria * mermaFactor;
            decimal matConMerma = item.MaterialesTotales * mermaFactor;
            decimal margenContrib = item.TarifaAcordada - matConMerma;
            if (margenContrib <= 0m || costoFijoTurnoConMerma <= 0m) return 0m;
            return Math.Ceiling(costoFijoTurnoConMerma / margenContrib);
        }

        private decimal GetItemMinGarantizadoUnits(CotizacionProduccionDetalle item)
        {
            if (item.ProduccionDiaria <= 0) return 0m;
            decimal eq = GetItemBreakevenUnits(item);
            return Math.Min(item.ProduccionDiaria, Math.Max(Math.Ceiling(item.ProduccionDiaria * 0.80m), Math.Ceiling(eq * 1.15m)));
        }

        private decimal CalculatedUnidadesPorHora => CurrentHorasTurno > 0m
            ? Math.Round((decimal)produccionDiaria / CurrentHorasTurno, 1)
            : produccionDiaria;

        // Costos de Personal y Cuadrilla por Turno
        private decimal EffectiveDiasMes => diasOperativosMes > 0m ? diasOperativosMes : 26m;

        private decimal CalculatedCostoDiarioPersona => HasSelectedPersonnel
            ? (EffectivePersonnelCmt / EffectiveDiasMes)
            : 0m;

        private decimal CalculatedCostoTurnoCuadrilla => CalculatedCostoDiarioPersona * Math.Max(1, cantidadTrabajadores);

        private decimal CalculatedCostoMensualCuadrilla => HasSelectedPersonnel
            ? (EffectivePersonnelCmt * Math.Max(1, cantidadTrabajadores) * SelectedPersonnelQuotes.Count)
            : 0m;

        private decimal CalculatedManoObraUnitaria => HasSelectedPersonnel
            ? ((produccionDiaria > 0) ? (CalculatedCostoTurnoCuadrilla / (decimal)produccionDiaria) : 0m)
            : manoObraUnitaria;

        // Costos de Materiales por Unidad del SKU activo
        private decimal CalculatedMateriales => materialesList
            .Where(x => selectedMateriales.Contains(x.Id))
            .Sum(x => GetMaterialCost(x.Id) * GetMaterialQuantity(x.Id));

        // Costo Prorrateado de Maquinaria tomado directamente del Catálogo Global (ProyeccionMensual)
        private decimal GetMachineryProratedCost(int id)
        {
            var maq = machineryList.FirstOrDefault(x => x.Id == id);
            return maq?.ProyeccionMensual ?? 0m;
        }

        private decimal CalculatedAmortizacionMensual => ProductionMachineryCatalog
            .Where(x => selectedMachinery.Contains(x.Id))
            .Sum(x => x.ProyeccionMensual);

        private decimal CalculatedCostoTurnoMaquinaria => CalculatedAmortizacionMensual / EffectiveDiasMes;

        private decimal CalculatedAmortizacionUnitaria => (produccionDiaria > 0)
            ? (CalculatedCostoTurnoMaquinaria / (decimal)produccionDiaria)
            : 0m;

        private decimal CalculatedBodegaMensual => WarehouseLogisticsCatalog
            .Where(x => selectedBodega.Contains(x.Id))
            .Sum(x => x.ProyeccionMensual);

        private decimal CalculatedCostoTurnoBodega => CalculatedBodegaMensual / EffectiveDiasMes;

        private decimal CalculatedBodegaUnitaria => (produccionDiaria > 0)
            ? (CalculatedCostoTurnoBodega / (decimal)produccionDiaria)
            : 0m;

        // Costo Unitario y Costo Acordado Calculado del SKU activo
        private decimal CalculatedCostoUnitarioBase => CalculatedManoObraUnitaria + CalculatedMateriales + CalculatedAmortizacionUnitaria + CalculatedBodegaUnitaria;

        private decimal CalculatedMermaCosto => CalculatedCostoUnitarioBase * (mermaPorcentaje / 100m);

        private decimal CalculatedCostoOperativoUnitario => CalculatedCostoUnitarioBase + CalculatedMermaCosto;

        private decimal CalculatedUtilidadUnitaria => (utilidadPorcentaje > 0m && utilidadPorcentaje < 100m)
            ? (CalculatedCostoOperativoUnitario / (1m - (utilidadPorcentaje / 100m))) - CalculatedCostoOperativoUnitario
            : 0m;

        private decimal CalculatedTarifaUnitaria => Math.Round(CalculatedCostoOperativoUnitario + CalculatedUtilidadUnitaria, 4);

        // Proyecciones por Turno y Mensual del SKU activo
        private decimal EffectiveTurnosAsignadosMes => turnosAsignadosMes > 0m ? turnosAsignadosMes : EffectiveDiasMes;

        private decimal CalculatedFacturacionDiaria => tarifaAcordada * (decimal)produccionDiaria;
        private decimal CalculatedCostoPorTurno => CalculatedCostoOperativoUnitario * (decimal)produccionDiaria;
        private decimal CalculatedUtilidadPorTurno => CalculatedFacturacionDiaria - CalculatedCostoPorTurno;

        private decimal CalculatedFacturacionMensual => CalculatedFacturacionDiaria * EffectiveTurnosAsignadosMes;
        private decimal CalculatedCostoMensualSku => CalculatedCostoPorTurno * EffectiveTurnosAsignadosMes;
        private decimal CalculatedUtilidadMensualSku => CalculatedFacturacionMensual - CalculatedCostoMensualSku;

        private decimal CalculatedMargenRealPorcentaje => tarifaAcordada > 0m
            ? ((tarifaAcordada - CalculatedCostoOperativoUnitario) / tarifaAcordada) * 100m
            : 0m;

        // Punto de equilibrio del turno
        private decimal CalculatedCostoFijoTurnoConMerma => (CalculatedCostoTurnoCuadrilla + CalculatedCostoTurnoMaquinaria + CalculatedCostoTurnoBodega) * (1m + (mermaPorcentaje / 100m));
        private decimal CalculatedMaterialUnitarioConMerma => CalculatedMateriales * (1m + (mermaPorcentaje / 100m));
        private decimal CalculatedMargenContribucionUnitario => tarifaAcordada - CalculatedMaterialUnitarioConMerma;

        private decimal CalculatedUnidadesBreakeven => (CalculatedMargenContribucionUnitario > 0m && CalculatedCostoFijoTurnoConMerma > 0m)
            ? Math.Ceiling(CalculatedCostoFijoTurnoConMerma / CalculatedMargenContribucionUnitario)
            : 0m;

        // Cálculos dinámicos consolidados del portafolio de SKUs
        private decimal GetItemTurnosMes(CotizacionProduccionDetalle x)
            => x.TurnosAsignadosMes > 0m ? x.TurnosAsignadosMes : (x.DiasOperativosMes > 0m ? x.DiasOperativosMes : 26m);

        private decimal GetItemCostoOperativoUnit(CotizacionProduccionDetalle x)
            => (x.ManoObraUnitaria + x.MaterialesTotales + x.AmortizacionUnitaria + x.BodegaUnitaria) * (1m + (x.MermaPorcentaje / 100m));

        private int GetSkuMachineryCount(string? sku)
        {
            if (string.IsNullOrWhiteSpace(sku)) return 0;
            return tempMaquinariaDetalles.Count(x => string.Equals(x.SkuNombre, sku, StringComparison.OrdinalIgnoreCase) && !IsBodegaConcept(x.TipoConcepto));
        }

        private int GetSkuBodegaCount(string? sku)
        {
            if (string.IsNullOrWhiteSpace(sku)) return 0;
            return tempMaquinariaDetalles.Count(x => string.Equals(x.SkuNombre, sku, StringComparison.OrdinalIgnoreCase) && IsBodegaConcept(x.TipoConcepto));
        }

        private string GetSkuMachinerySummary(string? sku)
        {
            if (string.IsNullOrWhiteSpace(sku)) return "Sin maquinaria propia asignada";
            var list = tempMaquinariaDetalles
                .Where(x => string.Equals(x.SkuNombre, sku, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (!list.Any()) return "Sin maquinaria propia asignada";
            return string.Join(" • ", list.Select(m => $"{m.Nombre} (C$ {GetCatalogOrSavedProratedCost(m):N2})"));
        }

        private decimal GetCatalogOrSavedProratedCost(CotizacionMaquinariaDetalle det)
        {
            if (det.MaquinariaId.HasValue)
            {
                var cat = machineryList.FirstOrDefault(x => x.Id == det.MaquinariaId.Value);
                if (cat != null) return cat.ProyeccionMensual;
            }
            return det.ProyeccionMensual;
        }

        private decimal ConsolidatedTurnosTotalesMes => currentItems.Sum(x => GetItemTurnosMes(x));
        private decimal ConsolidatedUnidadesMensuales => currentItems.Sum(x => x.ProduccionDiaria * GetItemTurnosMes(x));
        private decimal ConsolidatedCostoMensual => currentItems.Sum(x => GetItemCostoOperativoUnit(x) * x.ProduccionDiaria * GetItemTurnosMes(x));
        private decimal ConsolidatedFacturacionMensual => currentItems.Sum(x => x.TarifaAcordada * x.ProduccionDiaria * GetItemTurnosMes(x));
        private decimal ConsolidatedUtilidadMensual => ConsolidatedFacturacionMensual - ConsolidatedCostoMensual;
        private decimal ConsolidatedMargenPorcentaje => ConsolidatedFacturacionMensual > 0m
            ? (ConsolidatedUtilidadMensual / ConsolidatedFacturacionMensual) * 100m
            : 0m;

        protected override async Task OnInitializedAsync()
        {
            await LoadCatalogs();
            await LoadQuotes();
        }

        private void GoToCosteoPersonal()
        {
            NavManager.NavigateTo("/comercial/costeo-personal");
        }

        private async Task LoadCatalogs()
        {
            var res = await Mediator.Send(new GetCatalogosComercialQuery());
            if (res.Model != null && res.Model.Any())
            {
                var cats = res.Model.First();
                eppList = cats.Epp ?? new List<CatalogoEpp>();
                viaticosList = cats.Viaticos ?? new List<CatalogoViatico>();
                machineryList = cats.Maquinaria ?? new List<CatalogoMaquinaria>();
                materialesList = cats.Materiales ?? new List<CatalogoMaterial>();
            }
            SyncTarifaIfAuto();
        }

        private async Task LoadQuotes()
        {
            var res = await Mediator.Send(new GetCotizacionesQuery());
            if (res.Model != null)
            {
                savedQuotes = res.Model.Where(x => x.TipoCosteo == "Produccion").ToList();
                personnelQuotes = res.Model.Where(x => x.TipoCosteo == "Personal").ToList();

                if (selectedPersonnelQuoteId.HasValue)
                {
                    selectedPersonnelQuote = personnelQuotes.FirstOrDefault(x => x.Id == selectedPersonnelQuoteId.Value);
                    if (selectedPersonnelQuote != null && !selectedPersonnelQuoteIds.Any())
                    {
                        selectedPersonnelQuoteIds.Add(selectedPersonnelQuote.Id);
                    }
                }
            }
            SyncTarifaIfAuto();
        }

        private void SyncTarifaIfAuto()
        {
            if (!isTarifaManualOverride || tarifaAcordada <= 0m)
            {
                tarifaAcordada = Math.Round(CalculatedTarifaUnitaria, 2);
            }
        }

        private void ResetTarifaToSuggested()
        {
            isTarifaManualOverride = false;
            tarifaAcordada = Math.Round(CalculatedTarifaUnitaria, 2);
        }

        private void OnTarifaAcordadaManualChanged(decimal val)
        {
            tarifaAcordada = val;
            isTarifaManualOverride = Math.Abs(val - Math.Round(CalculatedTarifaUnitaria, 2)) > 0.004m;
        }

        // Recalcula todos los SKUs del portafolio actual con el Turno, Personas, Merma, Utilidad y Costos Prorrateados del Catálogo
        private void RecalculatePortfolioItems(bool showToast = false)
        {
            if (!currentItems.Any()) return;

            if (showToast)
            {
                manualOverrideSkus.Clear();
            }

            string turnoActual = CurrentTurnoNombre;
            int workers = Math.Max(1, cantidadTrabajadores);
            decimal diasBase = EffectiveDiasMes;

            foreach (var item in currentItems)
            {
                bool wasManual = !showToast && !string.IsNullOrWhiteSpace(item.SkuNombre) && manualOverrideSkus.Contains(item.SkuNombre);

                item.Turno = turnoActual;
                item.CantidadTrabajadores = workers;
                item.DiasOperativosMes = diasBase;
                item.PersonalCotizacionId = selectedPersonnelQuoteId;
                item.MermaPorcentaje = mermaPorcentaje;
                item.UtilidadPorcentaje = utilidadPorcentaje;

                if (HasSelectedPersonnel)
                {
                    decimal costoTurnoCuadrilla = (EffectivePersonnelCmt / diasBase) * workers;
                    item.ManoObraUnitaria = item.ProduccionDiaria > 0 ? Math.Round(costoTurnoCuadrilla / item.ProduccionDiaria, 4) : 0m;
                }
                else
                {
                    item.ManoObraUnitaria = manoObraUnitaria;
                }

                // Actualizar maquinaria efectiva y bodega/logística de este SKU con el costo prorrateado vigente del catálogo
                var skuMaqs = tempMaquinariaDetalles
                    .Where(x => string.Equals(x.SkuNombre, item.SkuNombre, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                decimal amortMensualSku = 0m;
                decimal bodegaMensualSku = 0m;
                foreach (var m in skuMaqs)
                {
                    if (m.MaquinariaId.HasValue)
                    {
                        var catM = machineryList.FirstOrDefault(c => c.Id == m.MaquinariaId.Value);
                        if (catM != null)
                        {
                            m.Nombre = catM.Nombre;
                            m.Precio = catM.Precio;
                            m.Cantidad = catM.Cantidad;
                            m.MesesProyeccion = catM.MesesProyeccion;
                            m.Personas = catM.Personas;
                            m.PorcentajeRepuestos = catM.PorcentajeRepuestos;
                            m.TipoConcepto = catM.TipoConcepto;
                            m.ProyeccionMensual = catM.ProyeccionMensual;
                        }
                    }
                    if (IsBodegaConcept(m.TipoConcepto))
                        bodegaMensualSku += m.ProyeccionMensual;
                    else
                        amortMensualSku += m.ProyeccionMensual;
                }

                item.AmortizacionUnitaria = item.ProduccionDiaria > 0
                    ? Math.Round((amortMensualSku / diasBase) / item.ProduccionDiaria, 4)
                    : 0m;
                item.BodegaUnitaria = item.ProduccionDiaria > 0
                    ? Math.Round((bodegaMensualSku / diasBase) / item.ProduccionDiaria, 4)
                    : 0m;

                var skuMats = tempMaterialDetalles
                    .Where(x => string.Equals(x.SkuNombre, item.SkuNombre, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (skuMats.Any())
                {
                    item.MaterialesTotales = skuMats.Sum(m => m.Cantidad * m.CostoUnitario);
                }

                decimal costoBase = item.ManoObraUnitaria + item.MaterialesTotales + item.AmortizacionUnitaria + item.BodegaUnitaria;
                decimal costoOp = costoBase * (1m + (item.MermaPorcentaje / 100m));
                decimal calcPrice = (item.UtilidadPorcentaje > 0m && item.UtilidadPorcentaje < 100m)
                    ? Math.Round(costoOp / (1m - (item.UtilidadPorcentaje / 100m)), 4)
                    : Math.Round(costoOp, 4);

                item.TarifaSugerida = calcPrice;
                if (!wasManual)
                {
                    item.TarifaAcordada = Math.Round(calcPrice, 2);
                }
            }

            if (showToast)
            {
                Snackbar.Add($"Se recalcularon {currentItems.Count} SKUs con los costos vigentes de personal, turno y catálogo de maquinaria.", Severity.Success);
            }
        }

        private void OnEmpresaFilterChanged(string val)
        {
            selectedFilterEmpresa = val;
            if (string.IsNullOrWhiteSpace(cliente) && !string.IsNullOrWhiteSpace(val))
            {
                cliente = val;
            }

            var companyShifts = personnelQuotes.Where(x => x.ClienteNombre == selectedFilterEmpresa).ToList();
            if (companyShifts.Any())
            {
                var preferred = companyShifts.FirstOrDefault(x => !IsNightShift(x.PersonalDetalle?.Turno)) ?? companyShifts.First();
                OnPersonnelQuoteChanged(preferred.Id);
            }
            else
            {
                selectedPersonnelQuoteIds.Clear();
                selectedPersonnelQuoteId = null;
                selectedPersonnelQuote = null;
                SyncTarifaIfAuto();
                RecalculatePortfolioItems();
            }
        }

        private void OnPersonnelQuoteChanged(Guid? id)
        {
            selectedPersonnelQuoteIds.Clear();
            if (id.HasValue)
            {
                selectedPersonnelQuoteIds.Add(id.Value);
            }
            ApplyPersonnelSelectionChanged();
        }

        private void OnTogglePersonnelQuote(Guid id)
        {
            if (selectedPersonnelQuoteIds.Contains(id))
            {
                if (selectedPersonnelQuoteIds.Count > 1)
                {
                    selectedPersonnelQuoteIds.Remove(id);
                }
            }
            else
            {
                selectedPersonnelQuoteIds.Add(id);
            }
            ApplyPersonnelSelectionChanged();
        }

        private void OnSelectAllCompanyShifts()
        {
            if (string.IsNullOrWhiteSpace(selectedFilterEmpresa)) return;
            var companyShifts = personnelQuotes.Where(x => x.ClienteNombre == selectedFilterEmpresa).ToList();
            if (!companyShifts.Any()) return;

            selectedPersonnelQuoteIds.Clear();
            foreach (var s in companyShifts)
            {
                selectedPersonnelQuoteIds.Add(s.Id);
            }
            ApplyPersonnelSelectionChanged();
        }

        private void ApplyPersonnelSelectionChanged()
        {
            var sel = SelectedPersonnelQuotes;
            selectedPersonnelQuote = sel.FirstOrDefault();
            selectedPersonnelQuoteId = selectedPersonnelQuote?.Id;

            if (selectedPersonnelQuote != null)
            {
                decimal hrs = CurrentHorasTurno;
                if (hrs == 12m && diasOperativosMes == 26m)
                {
                    diasOperativosMes = 16m;
                    turnosAsignadosMes = 16m;
                }
                else if (hrs <= 8m && diasOperativosMes == 16m)
                {
                    diasOperativosMes = 26m;
                    turnosAsignadosMes = 26m;
                }
            }
            SyncTarifaIfAuto();
            RecalculatePortfolioItems();
        }

        private void OnCantidadTrabajadoresChanged(int val)
        {
            cantidadTrabajadores = Math.Max(1, val);
            SyncTarifaIfAuto();
            RecalculatePortfolioItems();
        }

        private void OnDiasOperativosMesChanged(decimal val)
        {
            decimal oldDias = diasOperativosMes;
            diasOperativosMes = val > 0m ? val : 26m;
            if (turnosAsignadosMes == oldDias)
            {
                turnosAsignadosMes = diasOperativosMes;
            }
            SyncTarifaIfAuto();
            RecalculatePortfolioItems();
        }

        private void OnProduccionDiariaChanged(int val)
        {
            produccionDiaria = Math.Max(1, val);
            SyncTarifaIfAuto();
        }

        private void OnUnidadesPorHoraChanged(decimal packsHora)
        {
            if (packsHora > 0m)
            {
                produccionDiaria = Math.Max(1, (int)Math.Round(packsHora * CurrentHorasTurno, 0));
                SyncTarifaIfAuto();
            }
        }

        private void OnMermaChanged(decimal val)
        {
            mermaPorcentaje = Math.Max(0m, val);
            SyncTarifaIfAuto();
            RecalculatePortfolioItems();
        }

        private void OnUtilidadChanged(decimal val)
        {
            utilidadPorcentaje = Math.Clamp(val, 0m, 95m);
            SyncTarifaIfAuto();
            RecalculatePortfolioItems();
        }

        private void OnManoObraManualChanged(decimal val)
        {
            manoObraUnitaria = Math.Max(0m, val);
            SyncTarifaIfAuto();
            RecalculatePortfolioItems();
        }

        // Materiales del SKU activo
        private decimal GetMaterialCost(int id)
        {
            if (customMaterialesCosts.TryGetValue(id, out var cost))
                return cost;
            var item = materialesList.FirstOrDefault(x => x.Id == id);
            return item?.CostoUnitario ?? 0m;
        }

        private decimal GetMaterialQuantity(int id)
        {
            if (customMaterialesQuantities.TryGetValue(id, out var q))
                return q;
            return 1m;
        }

        private void SetMaterialCost(int id, decimal cost)
        {
            customMaterialesCosts[id] = cost;
            SyncTarifaIfAuto();
        }

        private void SetMaterialQuantity(int id, decimal qty)
        {
            customMaterialesQuantities[id] = qty;
            SyncTarifaIfAuto();
        }

        private void AddMaterialRow(int? id)
        {
            if (id.HasValue)
            {
                selectedMateriales.Add(id.Value);
                if (!customMaterialesQuantities.ContainsKey(id.Value))
                {
                    customMaterialesQuantities[id.Value] = 1m;
                }
                if (!customMaterialesCosts.ContainsKey(id.Value))
                {
                    var item = materialesList.FirstOrDefault(x => x.Id == id.Value);
                    if (item != null)
                    {
                        customMaterialesCosts[id.Value] = item.CostoUnitario;
                    }
                }
                SyncTarifaIfAuto();
            }
            selectedMaterialToAdd = null;
        }

        private void RemoveMaterialRow(int id)
        {
            selectedMateriales.Remove(id);
            SyncTarifaIfAuto();
        }

        private void ClearSelectedMateriales()
        {
            selectedMateriales.Clear();
            customMaterialesCosts.Clear();
            customMaterialesQuantities.Clear();
            SyncTarifaIfAuto();
        }

        // Maquinaria efectiva del SKU activo (toma directamente Nombre y ProyeccionMensual del catálogo)
        private void AddMachineryRow(int? id)
        {
            if (id.HasValue)
            {
                selectedMachinery.Add(id.Value);
                SyncTarifaIfAuto();
            }
            selectedMachineryToAdd = null;
        }

        private void SelectAllMachineryForSku()
        {
            foreach (var maq in ProductionMachineryCatalog)
            {
                selectedMachinery.Add(maq.Id);
            }
            SyncTarifaIfAuto();
        }

        private void SelectOnlyMaintenanceForSku()
        {
            selectedMachinery.Clear();
            foreach (var maq in ProductionMachineryCatalog.Where(x => string.Equals(x.TipoConcepto, "Mantenimiento", StringComparison.OrdinalIgnoreCase)))
            {
                selectedMachinery.Add(maq.Id);
            }
            SyncTarifaIfAuto();
        }

        private void RemoveMachineryRow(int id)
        {
            selectedMachinery.Remove(id);
            SyncTarifaIfAuto();
        }

        private void ClearSelectedMachinery()
        {
            selectedMachinery.Clear();
            SyncTarifaIfAuto();
        }

        // Infraestructura de Bodega y Logística del SKU activo
        private void AddBodegaRow(int? id)
        {
            if (id.HasValue)
            {
                selectedBodega.Add(id.Value);
                SyncTarifaIfAuto();
            }
            selectedBodegaToAdd = null;
        }

        private void SelectAllBodegaForSku()
        {
            foreach (var bod in WarehouseLogisticsCatalog)
            {
                selectedBodega.Add(bod.Id);
            }
            SyncTarifaIfAuto();
        }

        private void RemoveBodegaRow(int id)
        {
            selectedBodega.Remove(id);
            SyncTarifaIfAuto();
        }

        private void ClearSelectedBodega()
        {
            selectedBodega.Clear();
            SyncTarifaIfAuto();
        }

        private void ApplyCurrentBodegaToAllPortfolioSkus()
        {
            if (!currentItems.Any())
            {
                Snackbar.Add("Agregue o cargue primero los SKUs en el portafolio.", Severity.Info);
                return;
            }

            foreach (var item in currentItems)
            {
                tempMaquinariaDetalles.RemoveAll(x => string.Equals(x.SkuNombre, item.SkuNombre, StringComparison.OrdinalIgnoreCase) && IsBodegaConcept(x.TipoConcepto));
                foreach (var bodId in selectedBodega)
                {
                    var bodInfo = WarehouseLogisticsCatalog.FirstOrDefault(x => x.Id == bodId);
                    if (bodInfo != null)
                    {
                        tempMaquinariaDetalles.Add(new CotizacionMaquinariaDetalle
                        {
                            MaquinariaId = bodId,
                            Nombre = bodInfo.Nombre,
                            Precio = bodInfo.Precio,
                            Cantidad = bodInfo.Cantidad,
                            MesesProyeccion = bodInfo.MesesProyeccion,
                            Personas = bodInfo.Personas,
                            PorcentajeRepuestos = bodInfo.PorcentajeRepuestos,
                            TipoConcepto = "Bodega",
                            ProyeccionMensual = bodInfo.ProyeccionMensual,
                            SkuNombre = item.SkuNombre
                        });
                    }
                }
            }

            RecalculatePortfolioItems(true);
        }

        // Guardar o agregar SKU desde el panel derecho
        private void SaveOrAddSkuToQuote()
        {
            if (string.IsNullOrWhiteSpace(skuNombre))
            {
                Snackbar.Add("Debe ingresar la descripción del SKU / Producto.", Severity.Warning);
                return;
            }

            if (tarifaAcordada <= 0m)
            {
                Snackbar.Add("El costo acordado por unidad debe ser mayor a cero.", Severity.Warning);
                return;
            }

            string cleanSku = skuNombre.Trim();
            string turnoActual = CurrentTurnoNombre;

            if (currentItems.Any(x => !ReferenceEquals(x, editingSkuItem)
                                   && x.SkuNombre.Equals(cleanSku, StringComparison.OrdinalIgnoreCase)))
            {
                Snackbar.Add($"El SKU '{cleanSku}' ya existe en la cotización actual.", Severity.Warning);
                return;
            }

            if (editingSkuItem != null)
            {
                // Actualizar el SKU existente en su misma posición de la grilla
                string oldSku = editingOriginalSkuName ?? editingSkuItem.SkuNombre;

                editingSkuItem.SkuNombre = cleanSku;
                editingSkuItem.Turno = turnoActual;
                editingSkuItem.ProduccionDiaria = produccionDiaria;
                editingSkuItem.CantidadTrabajadores = Math.Max(1, cantidadTrabajadores);
                editingSkuItem.DiasOperativosMes = EffectiveDiasMes;
                editingSkuItem.TurnosAsignadosMes = EffectiveTurnosAsignadosMes;
                editingSkuItem.ManoObraUnitaria = CalculatedManoObraUnitaria;
                editingSkuItem.MaterialesTotales = CalculatedMateriales;
                editingSkuItem.MermaPorcentaje = mermaPorcentaje;
                editingSkuItem.UtilidadPorcentaje = utilidadPorcentaje;
                editingSkuItem.AmortizacionUnitaria = CalculatedAmortizacionUnitaria;
                editingSkuItem.BodegaUnitaria = CalculatedBodegaUnitaria;
                editingSkuItem.PersonalCotizacionId = selectedPersonnelQuoteId;
                editingSkuItem.TarifaSugerida = CalculatedTarifaUnitaria;
                editingSkuItem.TarifaAcordada = tarifaAcordada;

                tempMaterialDetalles.RemoveAll(x => string.Equals(x.SkuNombre, oldSku, StringComparison.OrdinalIgnoreCase)
                                                 || string.Equals(x.SkuNombre, cleanSku, StringComparison.OrdinalIgnoreCase));
                tempMaquinariaDetalles.RemoveAll(x => string.Equals(x.SkuNombre, oldSku, StringComparison.OrdinalIgnoreCase)
                                                   || string.Equals(x.SkuNombre, cleanSku, StringComparison.OrdinalIgnoreCase));

                if (isTarifaManualOverride)
                {
                    manualOverrideSkus.Remove(oldSku);
                    manualOverrideSkus.Add(cleanSku);
                }
                else
                {
                    manualOverrideSkus.Remove(oldSku);
                    manualOverrideSkus.Remove(cleanSku);
                }

                PersistCurrentSkuDetails(cleanSku);

                Snackbar.Add($"SKU '{cleanSku}' actualizado en la cotización.", Severity.Success);
                editingSkuItem = null;
                editingOriginalSkuName = null;
                skuNombre = "";
                isTarifaManualOverride = false;
                SyncTarifaIfAuto();
                return;
            }

            var item = new CotizacionProduccionDetalle
            {
                SkuNombre = cleanSku,
                Turno = turnoActual,
                ProduccionDiaria = produccionDiaria,
                CantidadTrabajadores = Math.Max(1, cantidadTrabajadores),
                DiasOperativosMes = EffectiveDiasMes,
                TurnosAsignadosMes = EffectiveTurnosAsignadosMes,
                ManoObraUnitaria = CalculatedManoObraUnitaria,
                MaterialesTotales = CalculatedMateriales,
                MermaPorcentaje = mermaPorcentaje,
                UtilidadPorcentaje = utilidadPorcentaje,
                AmortizacionUnitaria = CalculatedAmortizacionUnitaria,
                BodegaUnitaria = CalculatedBodegaUnitaria,
                PersonalCotizacionId = selectedPersonnelQuoteId,
                TarifaSugerida = CalculatedTarifaUnitaria,
                TarifaAcordada = tarifaAcordada
            };

            currentItems.Add(item);

            tempMaterialDetalles.RemoveAll(x => string.Equals(x.SkuNombre, cleanSku, StringComparison.OrdinalIgnoreCase));
            tempMaquinariaDetalles.RemoveAll(x => string.Equals(x.SkuNombre, cleanSku, StringComparison.OrdinalIgnoreCase));
            if (isTarifaManualOverride)
            {
                manualOverrideSkus.Add(cleanSku);
            }
            PersistCurrentSkuDetails(cleanSku);

            Snackbar.Add($"SKU '{cleanSku}' agregado a la cotización.", Severity.Success);

            if (importedProducts.Any() && currentProductIndex >= 0 && currentProductIndex < importedProducts.Count - 1)
            {
                currentProductIndex++;
                skuNombre = importedProducts[currentProductIndex];
            }
            else
            {
                skuNombre = "";
            }

            isTarifaManualOverride = false;
            SyncTarifaIfAuto();
        }

        private void PersistCurrentSkuDetails(string cleanSku)
        {
            foreach (var matId in selectedMateriales)
            {
                var matInfo = materialesList.FirstOrDefault(x => x.Id == matId);
                if (matInfo != null)
                {
                    tempMaterialDetalles.Add(new CotizacionMaterialDetalle
                    {
                        MaterialId = matId,
                        Nombre = matInfo.Nombre,
                        Cantidad = GetMaterialQuantity(matId),
                        CostoUnitario = GetMaterialCost(matId),
                        SkuNombre = cleanSku
                    });
                }
            }

            foreach (var maqId in selectedMachinery)
            {
                var maqInfo = ProductionMachineryCatalog.FirstOrDefault(x => x.Id == maqId);
                if (maqInfo != null)
                {
                    tempMaquinariaDetalles.Add(new CotizacionMaquinariaDetalle
                    {
                        MaquinariaId = maqId,
                        Nombre = maqInfo.Nombre,
                        Precio = maqInfo.Precio,
                        Cantidad = maqInfo.Cantidad,
                        MesesProyeccion = maqInfo.MesesProyeccion,
                        Personas = maqInfo.Personas,
                        PorcentajeRepuestos = maqInfo.PorcentajeRepuestos,
                        TipoConcepto = maqInfo.TipoConcepto,
                        ProyeccionMensual = maqInfo.ProyeccionMensual,
                        SkuNombre = cleanSku
                    });
                }
            }

            foreach (var bodId in selectedBodega)
            {
                var bodInfo = WarehouseLogisticsCatalog.FirstOrDefault(x => x.Id == bodId);
                if (bodInfo != null)
                {
                    tempMaquinariaDetalles.Add(new CotizacionMaquinariaDetalle
                    {
                        MaquinariaId = bodId,
                        Nombre = bodInfo.Nombre,
                        Precio = bodInfo.Precio,
                        Cantidad = bodInfo.Cantidad,
                        MesesProyeccion = bodInfo.MesesProyeccion,
                        Personas = bodInfo.Personas,
                        PorcentajeRepuestos = bodInfo.PorcentajeRepuestos,
                        TipoConcepto = "Bodega",
                        ProyeccionMensual = bodInfo.ProyeccionMensual,
                        SkuNombre = cleanSku
                    });
                }
            }
        }

        private void CancelSkuEdit()
        {
            editingSkuItem = null;
            editingOriginalSkuName = null;
            skuNombre = "";
            isTarifaManualOverride = false;
            SyncTarifaIfAuto();
        }

        private void RemoveProductFromQuote(CotizacionProduccionDetalle item)
        {
            if (ReferenceEquals(editingSkuItem, item))
            {
                CancelSkuEdit();
            }

            currentItems.Remove(item);
            if (!currentItems.Any(x => string.Equals(x.SkuNombre, item.SkuNombre, StringComparison.OrdinalIgnoreCase)))
            {
                tempMaterialDetalles.RemoveAll(x => string.Equals(x.SkuNombre, item.SkuNombre, StringComparison.OrdinalIgnoreCase));
                tempMaquinariaDetalles.RemoveAll(x => string.Equals(x.SkuNombre, item.SkuNombre, StringComparison.OrdinalIgnoreCase));
            }
            Snackbar.Add($"SKU '{item.SkuNombre}' removido de la cotización.", Severity.Info);
        }

        private void EditProductInQuote(CotizacionProduccionDetalle item)
        {
            editingSkuItem = item;
            editingOriginalSkuName = item.SkuNombre;

            skuNombre = item.SkuNombre;
            produccionDiaria = item.ProduccionDiaria;
            turnosAsignadosMes = item.TurnosAsignadosMes > 0m ? item.TurnosAsignadosMes : EffectiveDiasMes;

            // Cargar materiales específicos de este SKU
            selectedMateriales.Clear();
            customMaterialesCosts.Clear();
            customMaterialesQuantities.Clear();
            var mats = tempMaterialDetalles
                .Where(x => string.Equals(x.SkuNombre, item.SkuNombre, StringComparison.OrdinalIgnoreCase))
                .ToList();
            foreach (var mat in mats)
            {
                if (mat.MaterialId.HasValue)
                {
                    selectedMateriales.Add(mat.MaterialId.Value);
                    customMaterialesCosts[mat.MaterialId.Value] = mat.CostoUnitario;
                    customMaterialesQuantities[mat.MaterialId.Value] = mat.Cantidad;
                }
            }

            // Cargar la lista de maquinaria efectiva y bodega/logística específica de este SKU
            selectedMachinery.Clear();
            selectedBodega.Clear();
            var maqs = tempMaquinariaDetalles
                .Where(x => string.Equals(x.SkuNombre, item.SkuNombre, StringComparison.OrdinalIgnoreCase))
                .ToList();
            foreach (var maq in maqs)
            {
                CatalogoMaquinaria? matched = null;
                if (maq.MaquinariaId.HasValue)
                {
                    matched = machineryList.FirstOrDefault(c => c.Id == maq.MaquinariaId.Value);
                }
                matched ??= machineryList.FirstOrDefault(c => string.Equals(c.Nombre, maq.Nombre, StringComparison.OrdinalIgnoreCase));

                if (matched != null)
                {
                    if (IsBodegaConcept(matched.TipoConcepto))
                        selectedBodega.Add(matched.Id);
                    else
                        selectedMachinery.Add(matched.Id);
                }
            }

            // Si la tarifa acordada anterior fue editada manualmente en esta sesión, respetarla; de lo contrario recalcular con los costos actuales
            bool wasManual = !string.IsNullOrWhiteSpace(item.SkuNombre) && manualOverrideSkus.Contains(item.SkuNombre);
            if (wasManual)
            {
                tarifaAcordada = item.TarifaAcordada;
                isTarifaManualOverride = true;
            }
            else
            {
                isTarifaManualOverride = false;
                SyncTarifaIfAuto();
            }

            Snackbar.Add($"SKU '{item.SkuNombre}' cargado en el panel derecho para edición.", Severity.Info);
        }

        private void LoadQuoteToForm(Cotizacion quote)
        {
            editingQuoteId = quote.Id;
            editingNumeroCotizacion = quote.NumeroCotizacion;
            editingSkuItem = null;
            editingOriginalSkuName = null;
            manualOverrideSkus.Clear();
            cliente = quote.ClienteNombre;
            currentItems.Clear();
            tempMaterialDetalles.Clear();
            tempMaquinariaDetalles.Clear();

            if (quote.ProduccionDetalles != null && quote.ProduccionDetalles.Any())
            {
                currentItems = quote.ProduccionDetalles.ToList();
            }
            else if (quote.ProduccionDetalle != null)
            {
                currentItems.Add(quote.ProduccionDetalle);
            }

            if (quote.MaterialDetalles != null)
            {
                tempMaterialDetalles = quote.MaterialDetalles.ToList();
                if (currentItems.Any())
                {
                    var firstSku = currentItems.First().SkuNombre;
                    foreach (var mat in tempMaterialDetalles)
                    {
                        if (string.IsNullOrEmpty(mat.SkuNombre))
                        {
                            mat.SkuNombre = firstSku;
                        }
                    }
                }
            }

            if (quote.MaquinariaDetalles != null)
            {
                tempMaquinariaDetalles = quote.MaquinariaDetalles.ToList();
                if (currentItems.Any())
                {
                    var firstSku = currentItems.First().SkuNombre;
                    foreach (var maq in tempMaquinariaDetalles)
                    {
                        if (string.IsNullOrEmpty(maq.SkuNombre))
                        {
                            maq.SkuNombre = firstSku;
                        }
                    }
                }
            }

            // Sincronizar encabezado izquierdo con el turno y cuadrilla de la cotización
            var refItem = currentItems.FirstOrDefault();
            if (refItem != null)
            {
                cantidadTrabajadores = refItem.CantidadTrabajadores > 0 ? refItem.CantidadTrabajadores : 8;
                diasOperativosMes = refItem.DiasOperativosMes > 0m ? refItem.DiasOperativosMes : 26m;
                turnosAsignadosMes = refItem.TurnosAsignadosMes > 0m ? refItem.TurnosAsignadosMes : diasOperativosMes;
                mermaPorcentaje = refItem.MermaPorcentaje;
                utilidadPorcentaje = refItem.UtilidadPorcentaje > 0m ? refItem.UtilidadPorcentaje : 35m;
                manualTurno = string.IsNullOrWhiteSpace(refItem.Turno) ? "Diurno" : refItem.Turno;

                selectedPersonnelQuoteIds.Clear();
                if (refItem.PersonalCotizacionId.HasValue)
                {
                    selectedPersonnelQuoteId = refItem.PersonalCotizacionId.Value;
                    selectedPersonnelQuote = personnelQuotes.FirstOrDefault(x => x.Id == refItem.PersonalCotizacionId.Value);
                    if (selectedPersonnelQuote != null)
                    {
                        selectedFilterEmpresa = selectedPersonnelQuote.ClienteNombre;
                        bool isConsolidated = !string.IsNullOrWhiteSpace(refItem.Turno) &&
                            (refItem.Turno.Contains("2 Turnos", StringComparison.OrdinalIgnoreCase)
                             || refItem.Turno.Contains("Consolidado", StringComparison.OrdinalIgnoreCase)
                             || refItem.Turno.Contains("+", StringComparison.Ordinal));
                        var companyShifts = personnelQuotes.Where(x => x.ClienteNombre == selectedFilterEmpresa).ToList();
                        if (isConsolidated && companyShifts.Count > 1)
                        {
                            foreach (var sh in companyShifts)
                                selectedPersonnelQuoteIds.Add(sh.Id);
                        }
                        else
                        {
                            selectedPersonnelQuoteIds.Add(selectedPersonnelQuote.Id);
                        }
                    }
                }
                else
                {
                    selectedPersonnelQuoteId = null;
                    selectedPersonnelQuote = null;
                    manoObraUnitaria = refItem.ManoObraUnitaria;
                }

                // Pre-seleccionar en el panel derecho la maquinaria y bodega del primer SKU como base rápida
                selectedMachinery.Clear();
                selectedBodega.Clear();
                foreach (var maq in tempMaquinariaDetalles.Where(x => string.Equals(x.SkuNombre, refItem.SkuNombre, StringComparison.OrdinalIgnoreCase)))
                {
                    if (maq.MaquinariaId.HasValue)
                    {
                        var cat = machineryList.FirstOrDefault(c => c.Id == maq.MaquinariaId.Value);
                        if (cat != null)
                        {
                            if (IsBodegaConcept(cat.TipoConcepto))
                                selectedBodega.Add(cat.Id);
                            else
                                selectedMachinery.Add(cat.Id);
                        }
                    }
                }
            }

            // Actualizar costos del portafolio con los catálogos y costeo de personal vigentes
            RecalculatePortfolioItems();

            skuNombre = "";
            selectedMateriales.Clear();
            customMaterialesCosts.Clear();
            customMaterialesQuantities.Clear();
            isTarifaManualOverride = false;
            SyncTarifaIfAuto();

            activeTabIndex = 0;
            Snackbar.Add($"Cotización '{quote.NumeroCotizacion ?? cliente}' cargada ({currentItems.Count} SKUs).", Severity.Info);
        }

        private void ClearCurrentQuoteForm()
        {
            editingQuoteId = null;
            editingNumeroCotizacion = null;
            editingSkuItem = null;
            editingOriginalSkuName = null;
            manualOverrideSkus.Clear();
            cliente = "";
            skuNombre = "";
            produccionDiaria = 1000;
            cantidadTrabajadores = 8;
            diasOperativosMes = 26m;
            turnosAsignadosMes = 26m;
            mermaPorcentaje = 2.00m;
            utilidadPorcentaje = 35.00m;
            selectedFilterEmpresa = "";
            selectedPersonnelQuoteIds.Clear();
            selectedPersonnelQuoteId = null;
            selectedPersonnelQuote = null;
            currentItems.Clear();
            tempMaterialDetalles.Clear();
            tempMaquinariaDetalles.Clear();
            ClearSelectedMateriales();
            ClearSelectedMachinery();
            ClearSelectedBodega();
            isTarifaManualOverride = false;
            SyncTarifaIfAuto();
        }

        private async Task SaveQuote() => await SaveQuoteInternal(saveAsNew: false);
        private async Task SaveQuoteAsNew() => await SaveQuoteInternal(saveAsNew: true);

        private async Task SaveQuoteInternal(bool saveAsNew)
        {
            if (string.IsNullOrWhiteSpace(cliente))
            {
                Snackbar.Add("El nombre del cliente / proyecto es obligatorio.", Severity.Warning);
                return;
            }

            // Si el usuario estaba editando un SKU en el panel derecho y pulsó directamente Actualizar/Guardar Cotización, aplicar sus cambios
            if (editingSkuItem != null && !string.IsNullOrWhiteSpace(skuNombre))
            {
                SaveOrAddSkuToQuote();
            }

            if (!currentItems.Any())
            {
                Snackbar.Add("Debe agregar al menos un producto (SKU) a la cotización.", Severity.Warning);
                return;
            }

            // Asegurar que todos los ítems reflejen los costos vigentes de turno, cuadrilla, márgenes y catálogo al guardar/actualizar
            RecalculatePortfolioItems();

            bool isUpdate = !saveAsNew && editingQuoteId.HasValue;

            var quote = new Cotizacion
            {
                Id = isUpdate ? editingQuoteId!.Value : Guid.NewGuid(),
                NumeroCotizacion = isUpdate
                    ? (editingNumeroCotizacion ?? $"COT-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString().Split('-')[0].ToUpper()}")
                    : $"COT-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString().Split('-')[0].ToUpper()}",
                ClienteNombre = cliente.Trim(),
                TipoCosteo = "Produccion",
                UtilidadPorcentaje = currentItems.Average(x => x.UtilidadPorcentaje > 0m ? x.UtilidadPorcentaje : utilidadPorcentaje),
                CostoTotal = ConsolidatedCostoMensual,
                TarifaSugerida = ConsolidatedFacturacionMensual,
                TarifaAcordada = ConsolidatedFacturacionMensual,
                ProduccionDetalles = currentItems,
                MaterialDetalles = tempMaterialDetalles,
                MaquinariaDetalles = tempMaquinariaDetalles,
                Estado = "Borrador"
            };

            var res = await Mediator.Send(new SaveCotizacionCommand(quote));
            if (!res.Respuesta.ExisteError)
            {
                Snackbar.Add(isUpdate ? "Cotización de producción actualizada exitosamente." : "Nueva cotización de producción guardada exitosamente.", Severity.Success);
                ClearCurrentQuoteForm();
                await LoadQuotes();
            }
            else
            {
                Snackbar.Add("Error al guardar: " + res.Respuesta.MensajeError, Severity.Error);
            }
        }

        private async Task DeleteQuote(Guid id)
        {
            var res = await Mediator.Send(new DeleteCotizacionCommand(id));
            if (!res.Respuesta.ExisteError)
            {
                Snackbar.Add("Cotización eliminada.", Severity.Info);
                await LoadQuotes();
            }
            else
            {
                Snackbar.Add("Error al eliminar: " + res.Respuesta.MensajeError, Severity.Error);
            }
        }

        // GESTIÓN DE CATÁLOGOS LOCALES
        private void EditMaterial(CatalogoMaterial item)
        {
            editingMaterial = new CatalogoMaterial { Id = item.Id, Nombre = item.Nombre, CostoUnitario = item.CostoUnitario };
        }

        private void CancelEditMaterial()
        {
            editingMaterial = new CatalogoMaterial();
        }

        private async Task SaveMaterial()
        {
            if (string.IsNullOrWhiteSpace(editingMaterial.Nombre))
            {
                Snackbar.Add("El nombre del material es obligatorio.", Severity.Warning);
                return;
            }

            var res = await Mediator.Send(new SaveCatalogoMaterialCommand(editingMaterial));
            if (!res.Respuesta.ExisteError)
            {
                Snackbar.Add("Material guardado exitosamente.", Severity.Success);
                editingMaterial = new CatalogoMaterial();
                await LoadCatalogs();
            }
            else
            {
                Snackbar.Add("Error al guardar: " + res.Respuesta.MensajeError, Severity.Error);
            }
        }

        private async Task DeleteMaterial(int id)
        {
            var res = await Mediator.Send(new DeleteCatalogoMaterialCommand(id));
            if (!res.Respuesta.ExisteError)
            {
                Snackbar.Add("Material eliminado.", Severity.Info);
                await LoadCatalogs();
            }
            else
            {
                Snackbar.Add("Error al eliminar: " + res.Respuesta.MensajeError, Severity.Error);
            }
        }

        // MAQUINARIA
        private void EditMachinery(CatalogoMaquinaria item)
        {
            editingMachinery = new CatalogoMaquinaria
            {
                Id = item.Id,
                Nombre = item.Nombre,
                Precio = item.Precio,
                Cantidad = item.Cantidad,
                MesesProyeccion = item.MesesProyeccion,
                Personas = item.Personas > 0 ? item.Personas : 1,
                PorcentajeRepuestos = item.PorcentajeRepuestos,
                TipoConcepto = string.IsNullOrWhiteSpace(item.TipoConcepto) ? "Maquinaria" : item.TipoConcepto
            };
        }

        private void CancelEditMachinery()
        {
            editingMachinery = new CatalogoMaquinaria();
        }

        private async Task SaveMachinery()
        {
            if (string.IsNullOrWhiteSpace(editingMachinery.Nombre))
            {
                Snackbar.Add("El nombre es obligatorio.", Severity.Warning);
                return;
            }

            var res = await Mediator.Send(new SaveCatalogoMaquinariaCommand(editingMachinery));
            if (!res.Respuesta.ExisteError)
            {
                Snackbar.Add("Maquinaria guardada exitosamente.", Severity.Success);
                editingMachinery = new CatalogoMaquinaria();
                await LoadCatalogs();
                RecalculatePortfolioItems();
            }
            else
            {
                Snackbar.Add("Error al guardar: " + res.Respuesta.MensajeError, Severity.Error);
            }
        }

        private async Task DeleteMachinery(int id)
        {
            var res = await Mediator.Send(new DeleteCatalogoMaquinariaCommand(id));
            if (!res.Respuesta.ExisteError)
            {
                Snackbar.Add("Elemento eliminado del catálogo.", Severity.Info);
                await LoadCatalogs();
            }
            else
            {
                Snackbar.Add("Error al eliminar: " + res.Respuesta.MensajeError, Severity.Error);
            }
        }

        // BODEGA Y LOGÍSTICA (Catálogo tipo 'Bodega')
        private void OnBodegaUsdChanged(decimal? val)
        {
            bodegaCostoUsd = val;
            if (val.HasValue && val.Value > 0m && bodegaTipoCambio > 0m)
            {
                editingBodega.Precio = Math.Round(val.Value * bodegaTipoCambio, 2);
            }
        }

        private void OnBodegaTipoCambioChanged(decimal val)
        {
            bodegaTipoCambio = val > 0m ? val : 37.00m;
            if (bodegaCostoUsd.HasValue && bodegaCostoUsd.Value > 0m)
            {
                editingBodega.Precio = Math.Round(bodegaCostoUsd.Value * bodegaTipoCambio, 2);
            }
        }

        private void EditBodegaCatalog(CatalogoMaquinaria item)
        {
            editingBodega = new CatalogoMaquinaria
            {
                Id = item.Id,
                Nombre = item.Nombre,
                Precio = item.Precio,
                Cantidad = item.Cantidad > 0 ? item.Cantidad : 1,
                MesesProyeccion = item.MesesProyeccion > 0 ? item.MesesProyeccion : 1,
                Personas = item.Personas > 0 ? item.Personas : 1,
                PorcentajeRepuestos = item.PorcentajeRepuestos,
                TipoConcepto = "Bodega"
            };
            bodegaCostoUsd = bodegaTipoCambio > 0m ? Math.Round(item.Precio / bodegaTipoCambio, 2) : null;
        }

        private void CancelEditBodegaCatalog()
        {
            editingBodega = new CatalogoMaquinaria { TipoConcepto = "Bodega", Cantidad = 1, MesesProyeccion = 1, Personas = 2 };
            bodegaCostoUsd = null;
        }

        private async Task SaveBodegaCatalog()
        {
            if (string.IsNullOrWhiteSpace(editingBodega.Nombre))
            {
                Snackbar.Add("El nombre del rubro de bodega/logística es obligatorio.", Severity.Warning);
                return;
            }

            editingBodega.TipoConcepto = "Bodega";
            var res = await Mediator.Send(new SaveCatalogoMaquinariaCommand(editingBodega));
            if (!res.Respuesta.ExisteError)
            {
                Snackbar.Add("Rubro de bodega / logística guardado y cotizaciones actualizadas.", Severity.Success);
                CancelEditBodegaCatalog();
                await LoadCatalogs();
                await LoadQuotes();
                RecalculatePortfolioItems();
            }
            else
            {
                Snackbar.Add("Error al guardar: " + res.Respuesta.MensajeError, Severity.Error);
            }
        }

        // EPP
        private void EditEpp(CatalogoEpp item)
        {
            editingEpp = new CatalogoEpp
            {
                Id = item.Id,
                Nombre = item.Nombre,
                Cantidad = item.Cantidad,
                MesesProrrateo = item.MesesProrrateo,
                CostoUnitario = item.CostoUnitario
            };
        }

        private void CancelEditEpp()
        {
            editingEpp = new CatalogoEpp();
        }

        private async Task SaveEpp()
        {
            if (string.IsNullOrWhiteSpace(editingEpp.Nombre))
            {
                Snackbar.Add("El nombre es obligatorio.", Severity.Warning);
                return;
            }

            var res = await Mediator.Send(new SaveCatalogoEppCommand(editingEpp));
            if (!res.Respuesta.ExisteError)
            {
                Snackbar.Add("EPP guardado exitosamente.", Severity.Success);
                editingEpp = new CatalogoEpp();
                await LoadCatalogs();
            }
            else
            {
                Snackbar.Add("Error al guardar: " + res.Respuesta.MensajeError, Severity.Error);
            }
        }

        private async Task DeleteEpp(int id)
        {
            var res = await Mediator.Send(new DeleteCatalogoEppCommand(id));
            if (!res.Respuesta.ExisteError)
            {
                Snackbar.Add("EPP eliminado.", Severity.Info);
                await LoadCatalogs();
            }
            else
            {
                Snackbar.Add("Error al eliminar: " + res.Respuesta.MensajeError, Severity.Error);
            }
        }

        // VIATICOS
        private void EditViatico(CatalogoViatico item)
        {
            editingViatico = new CatalogoViatico { Id = item.Id, Nombre = item.Nombre, CostoMensual = item.CostoMensual };
        }

        private void CancelEditViatico()
        {
            editingViatico = new CatalogoViatico();
        }

        private async Task SaveViatico()
        {
            if (string.IsNullOrWhiteSpace(editingViatico.Nombre))
            {
                Snackbar.Add("El nombre es obligatorio.", Severity.Warning);
                return;
            }

            var res = await Mediator.Send(new SaveCatalogoViaticoCommand(editingViatico));
            if (!res.Respuesta.ExisteError)
            {
                Snackbar.Add("Viático guardado exitosamente.", Severity.Success);
                editingViatico = new CatalogoViatico();
                await LoadCatalogs();
            }
            else
            {
                Snackbar.Add("Error al guardar: " + res.Respuesta.MensajeError, Severity.Error);
            }
        }

        private async Task DeleteViatico(int id)
        {
            var res = await Mediator.Send(new DeleteCatalogoViaticoCommand(id));
            if (!res.Respuesta.ExisteError)
            {
                Snackbar.Add("Viático eliminado.", Severity.Info);
                await LoadCatalogs();
            }
            else
            {
                Snackbar.Add("Error al eliminar: " + res.Respuesta.MensajeError, Severity.Error);
            }
        }

        private async Task UploadExcelFile(Microsoft.AspNetCore.Components.Forms.InputFileChangeEventArgs e)
        {
            var file = e.File;
            if (file == null) return;

            try
            {
                using (var stream = file.OpenReadStream(maxAllowedSize: 10 * 1024 * 1024))
                {
                    using (var ms = new System.IO.MemoryStream())
                    {
                        await stream.CopyToAsync(ms);
                        var fileBytes = ms.ToArray();
                        var res = await Mediator.Send(new ParseProductsExcelCommand(fileBytes, file.Name));
                        if (!res.Respuesta.ExisteError && res.Model != null)
                        {
                            importedProducts = res.Model;
                            if (importedProducts.Any())
                            {
                                currentProductIndex = 0;
                                skuNombre = importedProducts[0];
                                showExcelPanel = true;
                                Snackbar.Add($"Se importaron {importedProducts.Count} productos. Iniciando cotización en serie.", Severity.Success);
                            }
                            else
                            {
                                Snackbar.Add("El Excel no contiene productos en la primera columna.", Severity.Warning);
                            }
                        }
                        else
                        {
                            Snackbar.Add("Error al leer Excel: " + res.Respuesta.MensajeError, Severity.Error);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Snackbar.Add("Error de carga: " + ex.Message, Severity.Error);
            }
        }

        private void ClearImportedProducts()
        {
            importedProducts.Clear();
            currentProductIndex = -1;
            skuNombre = "";
            Snackbar.Add("Lista de productos importados limpiada.", Severity.Info);
        }

        private void GoToPreviousProduct()
        {
            if (currentProductIndex > 0)
            {
                currentProductIndex--;
                skuNombre = importedProducts[currentProductIndex];
            }
        }

        private void GoToNextProduct()
        {
            if (currentProductIndex < importedProducts.Count - 1)
            {
                currentProductIndex++;
                skuNombre = importedProducts[currentProductIndex];
            }
        }

        private void ToggleRow(Cotizacion quote)
        {
            if (expandedQuotes.Contains(quote))
                expandedQuotes.Remove(quote);
            else
                expandedQuotes.Add(quote);
        }

        private void OnInlinePortfolioTarifaChanged(CotizacionProduccionDetalle item, decimal val)
        {
            if (val > 0m)
            {
                item.TarifaAcordada = val;
                if (!string.IsNullOrWhiteSpace(item.SkuNombre))
                {
                    manualOverrideSkus.Add(item.SkuNombre);
                }
                if (ReferenceEquals(editingSkuItem, item))
                {
                    tarifaAcordada = val;
                    isTarifaManualOverride = true;
                }
            }
        }

        private async Task UpdateTarifaAcordada(Cotizacion quote, CotizacionProduccionDetalle det, decimal val)
        {
            det.TarifaAcordada = val;

            quote.CostoTotal = quote.ProduccionDetalles.Sum(x => GetItemCostoOperativoUnit(x) * x.ProduccionDiaria * GetItemTurnosMes(x));
            quote.TarifaSugerida = quote.ProduccionDetalles.Sum(x => x.TarifaSugerida * x.ProduccionDiaria * GetItemTurnosMes(x));
            quote.TarifaAcordada = quote.ProduccionDetalles.Sum(x => x.TarifaAcordada * x.ProduccionDiaria * GetItemTurnosMes(x));

            var res = await Mediator.Send(new SaveCotizacionCommand(quote));
            if (!res.Respuesta.ExisteError)
            {
                Snackbar.Add($"Costo acordado del SKU '{det.SkuNombre}' actualizado a C$ {val:N2}.", Severity.Success);
                await LoadQuotes();
            }
            else
            {
                Snackbar.Add("Error al actualizar costo acordado: " + res.Respuesta.MensajeError, Severity.Error);
            }
        }

        private List<CotizacionProduccionDetalle> GetQuoteDetailsList(Cotizacion quote)
        {
            if (quote.ProduccionDetalles != null && quote.ProduccionDetalles.Any())
            {
                return quote.ProduccionDetalles;
            }
            if (quote.ProduccionDetalle != null)
            {
                return new List<CotizacionProduccionDetalle> { quote.ProduccionDetalle };
            }
            return new List<CotizacionProduccionDetalle>();
        }

        private HashSet<CotizacionProduccionDetalle> GetSelectedSkusForPrint(Cotizacion quote)
        {
            if (!selectedSkusForPrint.TryGetValue(quote.Id, out var skus))
            {
                skus = GetQuoteDetailsList(quote).ToHashSet();
                selectedSkusForPrint[quote.Id] = skus;
            }
            return skus;
        }

        private void OnSelectedSkusChanged(Cotizacion quote, IEnumerable<CotizacionProduccionDetalle> selected)
        {
            selectedSkusForPrint[quote.Id] = selected.ToHashSet();
            StateHasChanged();
        }

        private async Task PrintConsolidatedCotizacion(Cotizacion quote)
        {
            var selectedDetails = GetSelectedSkusForPrint(quote);
            var skus = selectedDetails.Select(d => d.SkuNombre).Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
            if (!skus.Any())
            {
                Snackbar.Add("Debe seleccionar al menos un SKU para imprimir.", Severity.Warning);
                return;
            }
            isPrinting = true;
            StateHasChanged();
            try
            {
                var ids = new List<Guid> { quote.Id };
                var res = await Mediator.Send(new PrintCotizacionPdfQuery(ids, skus));
                if (!res.Respuesta.ExisteError && res.Model != null && !string.IsNullOrEmpty(res.Model.File))
                {
                    var fileBytes = Convert.FromBase64String(res.Model.File);
                    await JS.InvokeVoidAsync("saveAsFile", $"Cotizacion_{quote.ClienteNombre.Replace(" ", "_")}.pdf", fileBytes, "application/pdf");
                    Snackbar.Add("Cotización de producción generada y descargada.", Severity.Success);
                }
                else
                {
                    Snackbar.Add("Error al generar PDF: " + res.Respuesta.MensajeError, Severity.Error);
                }
            }
            finally
            {
                isPrinting = false;
                StateHasChanged();
            }
        }

        private async Task PrintConsolidatedCotizacionDesglose(Cotizacion quote)
        {
            var selectedDetails = GetSelectedSkusForPrint(quote);
            var skus = selectedDetails.Select(d => d.SkuNombre).Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
            if (!skus.Any())
            {
                Snackbar.Add("Debe seleccionar al menos un SKU para imprimir.", Severity.Warning);
                return;
            }
            isPrinting = true;
            StateHasChanged();
            try
            {
                var ids = new List<Guid> { quote.Id };
                var res = await Mediator.Send(new PrintCotizacionDesglosePdfQuery(ids, skus));
                if (!res.Respuesta.ExisteError && res.Model != null && !string.IsNullOrEmpty(res.Model.File))
                {
                    var fileBytes = Convert.FromBase64String(res.Model.File);
                    await JS.InvokeVoidAsync("saveAsFile", $"Cotizacion_Desglose_{quote.ClienteNombre.Replace(" ", "_")}.pdf", fileBytes, "application/pdf");
                    Snackbar.Add("Desglose de cotización generado y descargado.", Severity.Success);
                }
                else
                {
                    Snackbar.Add("Error al generar PDF de desglose: " + res.Respuesta.MensajeError, Severity.Error);
                }
            }
            finally
            {
                isPrinting = false;
                StateHasChanged();
            }
        }

        // =========================================================================
        // EXPORTACIÓN EXCEL (.XLSX) DE SKUS COTIZADAS Y METAS REALES DE PRODUCCIÓN
        // =========================================================================

        private async Task ExportCurrentPortfolioToExcel()
        {
            if (!currentItems.Any())
            {
                Snackbar.Add("Agregue al menos un SKU a la cotización para exportar.", Severity.Warning);
                return;
            }

            string numCot = string.IsNullOrWhiteSpace(editingNumeroCotizacion) ? "BORRADOR" : editingNumeroCotizacion!;
            string nomCli = string.IsNullOrWhiteSpace(cliente) ? "Cotizacion_Actual" : cliente;

            var exportRows = currentItems.Select(item => (
                NumeroCot: numCot,
                Cliente: nomCli,
                Item: item,
                Maqs: tempMaquinariaDetalles
                    .Where(m => string.Equals(m.SkuNombre, item.SkuNombre, StringComparison.OrdinalIgnoreCase))
                    .ToList()
            )).ToList();

            await GenerateProductionSkusExcelAsync($"Metas de Producción — {nomCli}", $"Metas_Produccion_{nomCli}", exportRows);
        }

        private async Task ExportSavedQuoteToExcel(Cotizacion quote)
        {
            var selectedDetails = GetSelectedSkusForPrint(quote);
            var list = selectedDetails.Any() ? selectedDetails.ToList() : GetQuoteDetailsList(quote);
            if (!list.Any())
            {
                Snackbar.Add("La cotización no contiene SKUs para exportar.", Severity.Warning);
                return;
            }

            string numCot = quote.NumeroCotizacion ?? "N/A";
            string nomCli = string.IsNullOrWhiteSpace(quote.ClienteNombre) ? "Cliente" : quote.ClienteNombre;
            var allMaqs = quote.MaquinariaDetalles ?? new List<CotizacionMaquinariaDetalle>();

            var exportRows = list.Select(item => (
                NumeroCot: numCot,
                Cliente: nomCli,
                Item: item,
                Maqs: allMaqs
                    .Where(m => string.Equals(m.SkuNombre, item.SkuNombre, StringComparison.OrdinalIgnoreCase))
                    .ToList()
            )).ToList();

            await GenerateProductionSkusExcelAsync($"Metas de Producción — {nomCli} ({numCot})", $"Metas_Produccion_{nomCli}", exportRows);
        }

        private async Task ExportAllSavedQuotesToExcel()
        {
            if (!savedQuotes.Any())
            {
                Snackbar.Add("No hay cotizaciones guardadas para exportar.", Severity.Warning);
                return;
            }

            var exportRows = new List<(string NumeroCot, string Cliente, CotizacionProduccionDetalle Item, List<CotizacionMaquinariaDetalle> Maqs)>();
            foreach (var quote in savedQuotes)
            {
                var list = GetQuoteDetailsList(quote);
                var allMaqs = quote.MaquinariaDetalles ?? new List<CotizacionMaquinariaDetalle>();
                string numCot = quote.NumeroCotizacion ?? "N/A";
                string nomCli = quote.ClienteNombre ?? "Cliente";

                foreach (var item in list)
                {
                    exportRows.Add((
                        NumeroCot: numCot,
                        Cliente: nomCli,
                        Item: item,
                        Maqs: allMaqs
                            .Where(m => string.Equals(m.SkuNombre, item.SkuNombre, StringComparison.OrdinalIgnoreCase))
                            .ToList()
                    ));
                }
            }

            await GenerateProductionSkusExcelAsync("Consolidado de SKUs Cotizadas y Metas Reales de Producción", "Consolidado_Metas_Produccion_SKUs", exportRows);
        }

        private static (string Codigo, string Descripcion) SplitSkuCodeAndDesc(string? rawSku, int index)
        {
            if (string.IsNullOrWhiteSpace(rawSku))
            {
                return ($"SKU-{index:D3}", "Servicio de Producción / Actividad");
            }
            var raw = rawSku.Trim();
            int dashIdx = raw.IndexOf('-');
            if (dashIdx > 0 && dashIdx <= 22)
            {
                var left = raw.Substring(0, dashIdx).Trim();
                var right = raw.Substring(dashIdx + 1).Trim();
                if (!left.Contains(' ') && !string.IsNullOrWhiteSpace(right))
                {
                    return (left, right);
                }
            }
            return ($"ACT-{index:D3}", raw);
        }

        private async Task GenerateProductionSkusExcelAsync(
            string reportTitle,
            string fileNamePrefix,
            List<(string NumeroCot, string Cliente, CotizacionProduccionDetalle Item, List<CotizacionMaquinariaDetalle> Maqs)> rows)
        {
            try
            {
                string cleanPrefix = string.Concat(fileNamePrefix.Split(System.IO.Path.GetInvalidFileNameChars())).Replace(" ", "_");
                string fileName = $"{cleanPrefix}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";

                var workbook = new NPOI.XSSF.UserModel.XSSFWorkbook();
                var sheet = workbook.CreateSheet("Metas Producción SKUs");
                var df = workbook.CreateDataFormat();

                // Fuentes
                var titleFont = workbook.CreateFont();
                titleFont.IsBold = true;
                titleFont.FontHeightInPoints = 13;
                titleFont.Color = NPOI.HSSF.Util.HSSFColor.White.Index;

                var headerFont = workbook.CreateFont();
                headerFont.IsBold = true;
                headerFont.FontHeightInPoints = 10;
                headerFont.Color = NPOI.HSSF.Util.HSSFColor.White.Index;

                var boldFont = workbook.CreateFont();
                boldFont.IsBold = true;
                boldFont.FontHeightInPoints = 10;

                var goalFont = workbook.CreateFont();
                goalFont.IsBold = true;
                goalFont.FontHeightInPoints = 10;
                goalFont.Color = NPOI.HSSF.Util.HSSFColor.DarkGreen.Index;

                var warnFont = workbook.CreateFont();
                warnFont.IsBold = true;
                warnFont.FontHeightInPoints = 10;
                warnFont.Color = NPOI.HSSF.Util.HSSFColor.DarkRed.Index;

                // Estilos
                var bannerStyle = workbook.CreateCellStyle();
                bannerStyle.SetFont(titleFont);
                bannerStyle.FillForegroundColor = NPOI.HSSF.Util.HSSFColor.DarkBlue.Index;
                bannerStyle.FillPattern = NPOI.SS.UserModel.FillPattern.SolidForeground;
                bannerStyle.VerticalAlignment = NPOI.SS.UserModel.VerticalAlignment.Center;

                var headerStyle = workbook.CreateCellStyle();
                headerStyle.SetFont(headerFont);
                headerStyle.FillForegroundColor = NPOI.HSSF.Util.HSSFColor.RoyalBlue.Index;
                headerStyle.FillPattern = NPOI.SS.UserModel.FillPattern.SolidForeground;
                headerStyle.Alignment = NPOI.SS.UserModel.HorizontalAlignment.Center;
                headerStyle.VerticalAlignment = NPOI.SS.UserModel.VerticalAlignment.Center;
                headerStyle.WrapText = true;

                var headerGoalStyle = workbook.CreateCellStyle();
                headerGoalStyle.SetFont(headerFont);
                headerGoalStyle.FillForegroundColor = NPOI.HSSF.Util.HSSFColor.SeaGreen.Index;
                headerGoalStyle.FillPattern = NPOI.SS.UserModel.FillPattern.SolidForeground;
                headerGoalStyle.Alignment = NPOI.SS.UserModel.HorizontalAlignment.Center;
                headerGoalStyle.VerticalAlignment = NPOI.SS.UserModel.VerticalAlignment.Center;
                headerGoalStyle.WrapText = true;

                var headerWarnStyle = workbook.CreateCellStyle();
                headerWarnStyle.SetFont(headerFont);
                headerWarnStyle.FillForegroundColor = NPOI.HSSF.Util.HSSFColor.Brown.Index;
                headerWarnStyle.FillPattern = NPOI.SS.UserModel.FillPattern.SolidForeground;
                headerWarnStyle.Alignment = NPOI.SS.UserModel.HorizontalAlignment.Center;
                headerWarnStyle.VerticalAlignment = NPOI.SS.UserModel.VerticalAlignment.Center;
                headerWarnStyle.WrapText = true;

                var intStyle = workbook.CreateCellStyle();
                intStyle.DataFormat = df.GetFormat("#,##0");

                var dec1Style = workbook.CreateCellStyle();
                dec1Style.DataFormat = df.GetFormat("#,##0.0");

                var goalIntStyle = workbook.CreateCellStyle();
                goalIntStyle.SetFont(goalFont);
                goalIntStyle.DataFormat = df.GetFormat("#,##0");
                goalIntStyle.FillForegroundColor = NPOI.HSSF.Util.HSSFColor.LightGreen.Index;
                goalIntStyle.FillPattern = NPOI.SS.UserModel.FillPattern.SolidForeground;

                var goalDecStyle = workbook.CreateCellStyle();
                goalDecStyle.SetFont(goalFont);
                goalDecStyle.DataFormat = df.GetFormat("#,##0.0");
                goalDecStyle.FillForegroundColor = NPOI.HSSF.Util.HSSFColor.LightGreen.Index;
                goalDecStyle.FillPattern = NPOI.SS.UserModel.FillPattern.SolidForeground;

                var warnIntStyle = workbook.CreateCellStyle();
                warnIntStyle.SetFont(warnFont);
                warnIntStyle.DataFormat = df.GetFormat("#,##0");
                warnIntStyle.FillForegroundColor = NPOI.HSSF.Util.HSSFColor.LightYellow.Index;
                warnIntStyle.FillPattern = NPOI.SS.UserModel.FillPattern.SolidForeground;

                var warnDecStyle = workbook.CreateCellStyle();
                warnDecStyle.SetFont(warnFont);
                warnDecStyle.DataFormat = df.GetFormat("#,##0.0");
                warnDecStyle.FillForegroundColor = NPOI.HSSF.Util.HSSFColor.LightYellow.Index;
                warnDecStyle.FillPattern = NPOI.SS.UserModel.FillPattern.SolidForeground;

                var minGarFont = workbook.CreateFont();
                minGarFont.IsBold = true;
                minGarFont.FontHeightInPoints = 10;
                minGarFont.Color = NPOI.HSSF.Util.HSSFColor.DarkBlue.Index;

                var headerMinGarStyle = workbook.CreateCellStyle();
                headerMinGarStyle.SetFont(headerFont);
                headerMinGarStyle.FillForegroundColor = NPOI.HSSF.Util.HSSFColor.Indigo.Index;
                headerMinGarStyle.FillPattern = NPOI.SS.UserModel.FillPattern.SolidForeground;
                headerMinGarStyle.Alignment = NPOI.SS.UserModel.HorizontalAlignment.Center;
                headerMinGarStyle.VerticalAlignment = NPOI.SS.UserModel.VerticalAlignment.Center;
                headerMinGarStyle.WrapText = true;

                var minGarIntStyle = workbook.CreateCellStyle();
                minGarIntStyle.SetFont(minGarFont);
                minGarIntStyle.DataFormat = df.GetFormat("#,##0");
                minGarIntStyle.FillForegroundColor = NPOI.HSSF.Util.HSSFColor.PaleBlue.Index;
                minGarIntStyle.FillPattern = NPOI.SS.UserModel.FillPattern.SolidForeground;

                var minGarCurrStyle = workbook.CreateCellStyle();
                minGarCurrStyle.SetFont(minGarFont);
                minGarCurrStyle.DataFormat = df.GetFormat("\"C$\" #,##0.00");
                minGarCurrStyle.FillForegroundColor = NPOI.HSSF.Util.HSSFColor.PaleBlue.Index;
                minGarCurrStyle.FillPattern = NPOI.SS.UserModel.FillPattern.SolidForeground;

                var curr2Style = workbook.CreateCellStyle();
                curr2Style.DataFormat = df.GetFormat("\"C$\" #,##0.00");

                var curr2BoldStyle = workbook.CreateCellStyle();
                curr2BoldStyle.SetFont(boldFont);
                curr2BoldStyle.DataFormat = df.GetFormat("\"C$\" #,##0.00");

                var curr4Style = workbook.CreateCellStyle();
                curr4Style.DataFormat = df.GetFormat("\"C$\" #,##0.0000");

                var pctStyle = workbook.CreateCellStyle();
                pctStyle.SetFont(boldFont);
                pctStyle.DataFormat = df.GetFormat("0.0%");

                var totalLabelStyle = workbook.CreateCellStyle();
                totalLabelStyle.SetFont(boldFont);
                totalLabelStyle.FillForegroundColor = NPOI.HSSF.Util.HSSFColor.Grey25Percent.Index;
                totalLabelStyle.FillPattern = NPOI.SS.UserModel.FillPattern.SolidForeground;

                var totalIntStyle = workbook.CreateCellStyle();
                totalIntStyle.SetFont(boldFont);
                totalIntStyle.DataFormat = df.GetFormat("#,##0");
                totalIntStyle.FillForegroundColor = NPOI.HSSF.Util.HSSFColor.Grey25Percent.Index;
                totalIntStyle.FillPattern = NPOI.SS.UserModel.FillPattern.SolidForeground;

                var totalDecStyle = workbook.CreateCellStyle();
                totalDecStyle.SetFont(boldFont);
                totalDecStyle.DataFormat = df.GetFormat("#,##0.0");
                totalDecStyle.FillForegroundColor = NPOI.HSSF.Util.HSSFColor.Grey25Percent.Index;
                totalDecStyle.FillPattern = NPOI.SS.UserModel.FillPattern.SolidForeground;

                var totalCurrStyle = workbook.CreateCellStyle();
                totalCurrStyle.SetFont(boldFont);
                totalCurrStyle.DataFormat = df.GetFormat("\"C$\" #,##0.00");
                totalCurrStyle.FillForegroundColor = NPOI.HSSF.Util.HSSFColor.Grey25Percent.Index;
                totalCurrStyle.FillPattern = NPOI.SS.UserModel.FillPattern.SolidForeground;

                // Fila 0: Título Ejecutivo
                var r0 = sheet.CreateRow(0);
                r0.HeightInPoints = 26;
                for (int i = 0; i <= 25; i++)
                {
                    var bc = r0.CreateCell(i);
                    bc.CellStyle = bannerStyle;
                }
                r0.GetCell(0).SetCellValue($"BUSSERSA — {reportTitle.ToUpperInvariant()}");
                sheet.AddMergedRegion(new NPOI.SS.Util.CellRangeAddress(0, 0, 0, 25));

                // Fila 1: Nota operativa de turnos legales y lectura de metas
                var r1 = sheet.CreateRow(1);
                r1.CreateCell(0).SetCellValue($"Generado: {DateTime.Now:dd/MM/yyyy HH:mm}  |  Amarillo = Equilibrio Interno (C$ 0)  |  Índigo/Celeste = MÍNIMO GARANTIZADO CLIENTE (80% Ganar-Ganar)  |  Verde = META REAL 100%");
                sheet.AddMergedRegion(new NPOI.SS.Util.CellRangeAddress(1, 1, 0, 25));

                // Fila 3: Encabezados de tabla
                int headerRowIdx = 3;
                var hr = sheet.CreateRow(headerRowIdx);
                hr.HeightInPoints = 34;

                string[] headers = new[]
                {
                    "Cotización No.",                                // 0  A
                    "Cliente / Escenario",                           // 1  B
                    "Código SKU",                                    // 2  C
                    "Descripción Producto / Actividad",              // 3  D
                    "Turno",                                         // 4  E
                    "Horas Turno",                                   // 5  F
                    "Personas",                                      // 6  G
                    "Tarifa Cotizada (C$/Ud)",                       // 7  H
                    "Costo Fijo Turno c/Merma (C$)",                 // 8  I
                    "MÍNIMO Equilibrio / Turno (Uds)",               // 9  J (Warn)
                    "MÍNIMO Equilibrio / Hora (Uds/h)",              // 10 K (Warn)
                    "MÍN. GARANTIZADO Cliente / Turno (80%)",        // 11 L (MinGar)
                    "MÍN. GARANTIZADO Cliente / Mes (Uds/Mes)",      // 12 M (MinGar)
                    "Facturación Mín. Garantizada / Mes (C$)",       // 13 N (MinGar)
                    "META REAL a Producir / Turno (Uds)",            // 14 O (Goal)
                    "META REAL a Producir / Hora (Uds/h)",           // 15 P (Goal)
                    "Meta por Persona / Turno (Uds)",                // 16 Q (Goal)
                    "Turnos Asignados / Mes",                        // 17 R
                    "META REAL Mensual (Uds/Mes)",                   // 18 S (Goal)
                    "Costo Op. Unit. c/Merma (C$)",                  // 19 T
                    "Costo Op. Mensual (C$)",                        // 20 U
                    "Utilidad en Mín. Garantizado / Mes (C$)",       // 21 V (MinGar)
                    "Facturación Meta 100% Mensual (C$)",            // 22 W
                    "Utilidad Bruta Meta 100% Mensual (C$)",         // 23 X
                    "% Margen Meta 100%",                            // 24 Y
                    "Equipos, Bodega, Seguro y Servicios Incluidos"  // 25 Z
                };

                for (int c = 0; c < headers.Length; c++)
                {
                    var hc = hr.CreateCell(c);
                    hc.SetCellValue(headers[c]);
                    if (c == 9 || c == 10)
                        hc.CellStyle = headerWarnStyle;
                    else if (c == 11 || c == 12 || c == 13 || c == 21)
                        hc.CellStyle = headerMinGarStyle;
                    else if (c == 14 || c == 15 || c == 16 || c == 18)
                        hc.CellStyle = headerGoalStyle;
                    else
                        hc.CellStyle = headerStyle;
                }

                int firstDataRow = headerRowIdx + 1;
                int rowIdx = firstDataRow;
                int seq = 1;

                foreach (var entry in rows)
                {
                    var item = entry.Item;
                    var row = sheet.CreateRow(rowIdx);
                    int excelRow = rowIdx + 1; // 1-based for Excel formulas

                    var (codigo, desc) = SplitSkuCodeAndDesc(item.SkuNombre, seq++);
                    string turnoLbl = string.IsNullOrWhiteSpace(item.Turno) ? "Diurno" : item.Turno;
                    decimal horas = GetItemHorasTurno(item);
                    int personas = Math.Max(1, item.CantidadTrabajadores);
                    decimal mermaFactor = 1m + (item.MermaPorcentaje / 100m);
                    decimal costoOpUnit = GetItemCostoOperativoUnit(item);
                    decimal costoFijoTurnoConMerma = (item.ManoObraUnitaria + item.AmortizacionUnitaria + item.BodegaUnitaria) * item.ProduccionDiaria * mermaFactor;
                    decimal matConMerma = item.MaterialesTotales * mermaFactor;
                    decimal turnosMes = GetItemTurnosMes(item);
                    string maqResumen = entry.Maqs != null && entry.Maqs.Any()
                        ? string.Join(" | ", entry.Maqs.Select(m => $"{m.Nombre} (C$ {m.ProyeccionMensual:N2}/mes)"))
                        : "Sin maquinaria ni bodega propia";

                    row.CreateCell(0).SetCellValue(entry.NumeroCot);
                    row.CreateCell(1).SetCellValue(entry.Cliente);
                    row.CreateCell(2).SetCellValue(codigo);
                    row.CreateCell(3).SetCellValue(desc);
                    row.CreateCell(4).SetCellValue(turnoLbl);

                    var cHoras = row.CreateCell(5);
                    cHoras.SetCellValue((double)horas);
                    cHoras.CellStyle = dec1Style;

                    var cPers = row.CreateCell(6);
                    cPers.SetCellValue(personas);
                    cPers.CellStyle = intStyle;

                    var cTarifa = row.CreateCell(7);
                    cTarifa.SetCellValue((double)item.TarifaAcordada);
                    cTarifa.CellStyle = curr2BoldStyle;

                    var cCostoFijo = row.CreateCell(8);
                    cCostoFijo.SetCellValue((double)Math.Round(costoFijoTurnoConMerma, 2));
                    cCostoFijo.CellStyle = curr2Style;

                    // J: Mínimo Equilibrio / Turno = ROUNDUP(I / (H - matConMerma), 0)
                    string matTerm = matConMerma > 0m
                        ? $"(H{excelRow}-{matConMerma.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture)})"
                        : $"H{excelRow}";
                    var cEqTurno = row.CreateCell(9);
                    cEqTurno.SetCellFormula($"IF({matTerm}>0,ROUNDUP(I{excelRow}/{matTerm},0),0)");
                    cEqTurno.CellStyle = warnIntStyle;

                    // K: Mínimo Equilibrio / Hora = J / F
                    var cEqHora = row.CreateCell(10);
                    cEqHora.SetCellFormula($"IF(F{excelRow}>0,J{excelRow}/F{excelRow},0)");
                    cEqHora.CellStyle = warnDecStyle;

                    // L: MÍNIMO GARANTIZADO Cliente / Turno (80% Meta o 115% Equilibrio)
                    var cMinGarTurno = row.CreateCell(11);
                    cMinGarTurno.SetCellFormula($"IF(O{excelRow}>0,MIN(O{excelRow},MAX(ROUNDUP(O{excelRow}*0.8,0),ROUNDUP(J{excelRow}*1.15,0))),0)");
                    cMinGarTurno.CellStyle = minGarIntStyle;

                    // M: MÍNIMO GARANTIZADO Cliente / Mes = ROUNDUP(L * R, 0)
                    var cMinGarMes = row.CreateCell(12);
                    cMinGarMes.SetCellFormula($"ROUNDUP(L{excelRow}*R{excelRow},0)");
                    cMinGarMes.CellStyle = minGarIntStyle;

                    // N: Facturación Mínima Garantizada / Mes = H * M
                    var cFactMinMes = row.CreateCell(13);
                    cFactMinMes.SetCellFormula($"H{excelRow}*M{excelRow}");
                    cFactMinMes.CellStyle = minGarCurrStyle;

                    // O: META REAL a Producir / Turno (Uds)
                    var cMetaTurno = row.CreateCell(14);
                    cMetaTurno.SetCellValue(item.ProduccionDiaria);
                    cMetaTurno.CellStyle = goalIntStyle;

                    // P: META REAL a Producir / Hora (Uds/h) = O / F
                    var cMetaHora = row.CreateCell(15);
                    cMetaHora.SetCellFormula($"IF(F{excelRow}>0,O{excelRow}/F{excelRow},0)");
                    cMetaHora.CellStyle = goalDecStyle;

                    // Q: Meta por Persona / Turno = O / G
                    var cMetaPers = row.CreateCell(16);
                    cMetaPers.SetCellFormula($"IF(G{excelRow}>0,O{excelRow}/G{excelRow},0)");
                    cMetaPers.CellStyle = goalDecStyle;

                    // R: Turnos Asignados / Mes
                    var cTurnos = row.CreateCell(17);
                    cTurnos.SetCellValue((double)turnosMes);
                    cTurnos.CellStyle = dec1Style;

                    // S: META REAL Mensual (Uds/Mes) = O * R
                    var cMetaMes = row.CreateCell(18);
                    cMetaMes.SetCellFormula($"O{excelRow}*R{excelRow}");
                    cMetaMes.CellStyle = goalIntStyle;

                    // T: Costo Operativo Unitario c/Merma
                    var cCostoOpU = row.CreateCell(19);
                    cCostoOpU.SetCellValue((double)Math.Round(costoOpUnit, 4));
                    cCostoOpU.CellStyle = curr4Style;

                    // U: Costo Operativo Mensual (100% Meta) = T * S
                    var cCostoMes = row.CreateCell(20);
                    cCostoMes.SetCellFormula($"T{excelRow}*S{excelRow}");
                    cCostoMes.CellStyle = curr2Style;

                    // V: Utilidad Neta en Mínimo Garantizado / Mes = N - (I * R + matConMerma * M)
                    string matVarMin = matConMerma > 0m
                        ? $"+({matConMerma.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture)}*M{excelRow})"
                        : "";
                    var cUtilMinMes = row.CreateCell(21);
                    cUtilMinMes.SetCellFormula($"N{excelRow}-(I{excelRow}*R{excelRow}{matVarMin})");
                    cUtilMinMes.CellStyle = minGarCurrStyle;

                    // W: Facturación Meta 100% Mensual = H * S
                    var cFactMes = row.CreateCell(22);
                    cFactMes.SetCellFormula($"H{excelRow}*S{excelRow}");
                    cFactMes.CellStyle = curr2BoldStyle;

                    // X: Utilidad Bruta Meta 100% Mensual = W - U
                    var cUtilMes = row.CreateCell(23);
                    cUtilMes.SetCellFormula($"W{excelRow}-U{excelRow}");
                    cUtilMes.CellStyle = curr2BoldStyle;

                    // Y: % Margen Real Meta 100% = X / W
                    var cMargen = row.CreateCell(24);
                    cMargen.SetCellFormula($"IF(W{excelRow}>0,X{excelRow}/W{excelRow},0)");
                    cMargen.CellStyle = pctStyle;

                    // Z: Equipos / Bodega / Seguro
                    row.CreateCell(25).SetCellValue(maqResumen);

                    rowIdx++;
                }

                // Fila de Totales
                if (rowIdx > firstDataRow)
                {
                    int startExcel = firstDataRow + 1;
                    int endExcel = rowIdx;
                    var tr = sheet.CreateRow(rowIdx);
                    tr.HeightInPoints = 22;

                    for (int c = 0; c <= 25; c++)
                    {
                        var tc = tr.CreateCell(c);
                        tc.CellStyle = totalLabelStyle;
                    }
                    tr.GetCell(3).SetCellValue("TOTAL CONSOLIDADO DEL PLAN Y MÍNIMO GARANTIZADO:");

                    var tMinMes = tr.GetCell(12);
                    tMinMes.SetCellFormula($"SUM(M{startExcel}:M{endExcel})");
                    tMinMes.CellStyle = totalIntStyle;

                    var tFactMin = tr.GetCell(13);
                    tFactMin.SetCellFormula($"SUM(N{startExcel}:N{endExcel})");
                    tFactMin.CellStyle = totalCurrStyle;

                    var tTurnos = tr.GetCell(17);
                    tTurnos.SetCellFormula($"SUM(R{startExcel}:R{endExcel})");
                    tTurnos.CellStyle = totalDecStyle;

                    var tUdsMes = tr.GetCell(18);
                    tUdsMes.SetCellFormula($"SUM(S{startExcel}:S{endExcel})");
                    tUdsMes.CellStyle = totalIntStyle;

                    var tCostoMes = tr.GetCell(20);
                    tCostoMes.SetCellFormula($"SUM(U{startExcel}:U{endExcel})");
                    tCostoMes.CellStyle = totalCurrStyle;

                    var tUtilMin = tr.GetCell(21);
                    tUtilMin.SetCellFormula($"SUM(V{startExcel}:V{endExcel})");
                    tUtilMin.CellStyle = totalCurrStyle;

                    var tFactMes = tr.GetCell(22);
                    tFactMes.SetCellFormula($"SUM(W{startExcel}:W{endExcel})");
                    tFactMes.CellStyle = totalCurrStyle;

                    var tUtilMes = tr.GetCell(23);
                    tUtilMes.SetCellFormula($"SUM(X{startExcel}:X{endExcel})");
                    tUtilMes.CellStyle = totalCurrStyle;

                    var tMargen = tr.GetCell(24);
                    int totExcel = rowIdx + 1;
                    tMargen.SetCellFormula($"IF(W{totExcel}>0,X{totExcel}/W{totExcel},0)");
                    tMargen.CellStyle = pctStyle;
                }

                // Anchos de columnas explícitos (evita System.Drawing en Blazor WASM)
                int[] widths = new[] { 24, 42, 15, 50, 12, 12, 11, 18, 22, 22, 22, 24, 24, 24, 24, 24, 20, 16, 22, 20, 20, 24, 22, 22, 14, 65 };
                for (int c = 0; c < widths.Length; c++)
                {
                    sheet.SetColumnWidth(c, widths[c] * 256);
                }

                sheet.ForceFormulaRecalculation = true;
                try
                {
                    NPOI.XSSF.UserModel.XSSFFormulaEvaluator.EvaluateAllFormulaCells(workbook);
                }
                catch
                {
                    // Excel evaluará las fórmulas automáticamente al abrir el libro
                }

                using var ms = new System.IO.MemoryStream();
                workbook.Write(ms);
                workbook.Close();
                string base64 = Convert.ToBase64String(ms.ToArray());

                await JS.InvokeVoidAsync("downloadFile", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", base64, fileName);
                Snackbar.Add($"Excel '{fileName}' descargado con las metas reales de producción y equilibrio por SKU.", Severity.Success);
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Error al generar Excel de metas de producción: {ex.Message}", Severity.Error);
            }
        }
    }
}
