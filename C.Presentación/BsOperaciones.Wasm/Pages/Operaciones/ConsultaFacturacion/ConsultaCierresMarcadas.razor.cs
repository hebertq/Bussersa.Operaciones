using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using MediatR;
using MudBlazor;
using BsOperaciones.Application.Features.Odoo.Queries;
using BsOperaciones.Application.Common.Strategy.Conciliacion;
using Modelo.ClasesGenericas;
using Modelo.Report;
using Modelo.Entidades.Entradas.Odoo;
using Utilidades.ClasesGenericas;

namespace BsOperaciones.Pages.Operaciones.ConsultaFacturacion
{
    public partial class ConsultaCierresMarcadas : ComponentBase
    {
        [Inject] protected IMediator _mediator { get; set; }
        [Inject] protected ISnackbar Snackbar { get; set; }
        [Inject] protected IJSRuntime JS { get; set; }
        [Inject] protected HostService.Interfaces.IOdooService OdooService { get; set; }

        protected List<ReporteCierreMarcadasDetalle> DatosCierreRaw = new();
        protected List<ReporteCierreMarcadasDetalle> DatosCierre = new();
        protected List<ConsolidadoCierre> ResumenPorArea = new();
        protected List<Combos> PayLoadOper = new();
        protected List<EmpleadosActivos> EmpleadosActivosMaster = new();
        protected List<int> YearsList = new();

        protected int operacionId = 0, anio = DateTime.Now.Year, mes = DateTime.Now.Month;
        protected int activeTabIndex = 0;
        protected void SetActiveTab(int index)
        {
            activeTabIndex = index;
            StateHasChanged();
        }
        protected bool esRango, isloading;
        protected DateTime? fchaInicio = DateTime.Now.Date.AddDays(-30), fchaFin = DateTime.Now.Date;
        protected string _searchMaestro = "", _searchDetalle = "";

        // Supervisores exclusion & catalog
        protected bool excluirSupervisores = true;
        protected bool mostrarModalSupervisores = false;
        protected HashSet<int> supervisoresIds = new();
        protected string _searchSupervisor = "";
        protected List<EmpleadoSupervisorItem> ListaEmpleadosSupervisores = new();

        public class EmpleadoSupervisorItem
        {
            public int IdEmpleado { get; set; }
            public string Nombre { get; set; } = string.Empty;
            public string Area { get; set; } = string.Empty;
            public string TipoEmpleado { get; set; } = string.Empty;
            public bool EsSupervisor { get; set; }
        }

        // Reglas de Cobro & Configuración
        protected bool mostrarModalReglas = false;
        protected ReglasCobroConfig ReglasConfig = new();

        protected IEnumerable<EmpleadoSupervisorItem> FilteredSupervisoresList =>
            string.IsNullOrWhiteSpace(_searchSupervisor)
                ? ListaEmpleadosSupervisores
                : ListaEmpleadosSupervisores.Where(x =>
                    (x.Nombre ?? "").Contains(_searchSupervisor, StringComparison.OrdinalIgnoreCase) ||
                    x.IdEmpleado.ToString().Contains(_searchSupervisor) ||
                    (x.Area ?? "").Contains(_searchSupervisor, StringComparison.OrdinalIgnoreCase));

        protected override async Task OnInitializedAsync()
        {
            YearsList = new List<int> { DateTime.Now.Year, DateTime.Now.Year - 1 };

            var resOper = await _mediator.Send(new GetAllCombosQuery("Operaciones"));
            PayLoadOper = resOper.Model ?? new();

            try
            {
                var resEmp = await _mediator.Send(new GetAllEmpleadosQuery());
                EmpleadosActivosMaster = resEmp.Model?.ToList() ?? new();
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error al cargar GetAllEmpleadosQuery: " + ex.Message);
            }

            await CargarSupervisoresConfig();
            await CargarReglasConfig();
        }

        protected async Task ConsultarReporte()
        {
            if (operacionId == 0)
            {
                Snackbar.Add("Seleccione un cliente para consultar.", Severity.Warning);
                return;
            }

            isloading = true;
            try
            {
                var response = esRango
                    ? await _mediator.Send(new GetReporteCierreClienteRangoQuery(operacionId, fchaInicio ?? DateTime.Now, fchaFin ?? DateTime.Now))
                    : await _mediator.Send(new GetReporteCierreClienteMesQuery(operacionId, anio, mes));

                if (response.Model != null)
                {
                    bool usaSemanaDomSab = operacionId == 27 || response.Model.Any(r => (r.regla_aplicada ?? "").Contains("Dom-Sáb", StringComparison.OrdinalIgnoreCase));
                    DateTime fechaBaseConsulta = esRango
                        ? (fchaInicio?.Date ?? (response.Model.Any() ? response.Model.Min(m => m.fecha_asistencia.Date) : DateTime.Today))
                        : new DateTime(anio, mes, 1);
                    DateTime inicioSemBase = ObtenerInicioSemana(fechaBaseConsulta, usaSemanaDomSab);

                    DatosCierreRaw = response.Model.Select(x =>
                    {
                        DateTime iniSemFila = ObtenerInicioSemana(x.fecha_asistencia.Date, usaSemanaDomSab);
                        DateTime finSemFila = iniSemFila.AddDays(6);
                        int numSemana = ((iniSemFila - inicioSemBase).Days / 7) + 1;
                        decimal hLaboradas = CalcularHorasEfectivasFila(x.entrada_movimiento, x.salida_movimiento, x.horas_totales, x.horas_extras);

                        var ticketsHe = ExtraerTicketsHeAutorizadas(x.tareas_he_autorizadas, x.ticket_autorizacion_id, x.regla_aplicada);
                        string tareasHeTexto = ticketsHe.Any() ? string.Join(", ", ticketsHe.Select(id => $"#{id}")) : string.Empty;

                        return new ReporteCierreMarcadasDetalle
                        {
                            Semana = $"Semana {numSemana}",
                            RangoSemana = $"{iniSemFila:dd/MM/yyyy} al {finSemFila:dd/MM/yyyy} ({(usaSemanaDomSab ? "Dom-Sáb" : "Lun-Dom")})",
                            fecha_asistencia = x.fecha_asistencia,
                            id_empleado = x.id_empleado,
                            nombre_empleado = x.nombre_empleado,
                            tipo_empleado = x.tipo_empleado,
                            area_nombre = x.area_nombre,
                            cargo = x.cargo,
                            entrada_movimiento = x.entrada_movimiento,
                            salida_movimiento = x.salida_movimiento,
                            HorasLaboradas = hLaboradas,
                            horas_totales = x.horas_totales,
                            horas_extras = x.horas_extras,
                            HorasNormalesCobrables = x.horas_normales_cobrables,
                            HorasExtrasCobrables = x.horas_extras_cobrables,
                            ReglaAplicada = x.regla_aplicada ?? string.Empty,
                            HorasNormalesDb = x.horas_normales_cobrables,
                            HorasExtrasDb = x.horas_extras_cobrables,
                            ReglaAplicadaDb = x.regla_aplicada ?? string.Empty,
                            HorasExtrasAutorizadas = x.horas_extras_autorizadas > 0
                                ? x.horas_extras_autorizadas
                                : (ticketsHe.Any() ? x.horas_extras_cobrables : 0m),
                            AutorizadoPor = x.autorizado_por ?? string.Empty,
                            TicketAutorizacionId = x.ticket_autorizacion_id ?? (ticketsHe.Any() ? ticketsHe[0] : null),
                            TareasHeAutorizadas = tareasHeTexto,
                            TicketsHeIds = ticketsHe,
                            EstadoAutorizacionHe = !string.IsNullOrWhiteSpace(x.estado_autorizacion_he)
                                ? x.estado_autorizacion_he
                                : (ticketsHe.Any() ? "AUTORIZADA" : string.Empty),
                            TokenReciboHe = x.token_recibo_he ?? string.Empty,
                            Turno = DeterminarTurnoOperativo(operacionId, x.entrada_movimiento, x.salida_movimiento, x.regla_aplicada)
                        };
                    }).ToList();

                    await CargarSupervisoresConfig();
                    await CargarReglasConfig();
                    AplicarFiltrosYTotales();

                    if (!DatosCierreRaw.Any()) Snackbar.Add("No se encontraron registros.", Severity.Info);
                }
                else if (response?.Respuesta != null && response.Respuesta.ExisteError)
                {
                    Snackbar.Add(response.Respuesta.MensajeError ?? "Error al consultar los registros del cliente.", Severity.Error);
                }
                else
                {
                    Snackbar.Add("No se encontraron registros para la consulta realizada.", Severity.Info);
                }
            }
            catch (Exception ex)
            {
                Snackbar.Add("Error al consultar: " + ex.Message, Severity.Error);
            }
            finally { isloading = false; }
        }

        protected async Task CargarSupervisoresConfig()
        {
            try
            {
                string? json = await JS.InvokeAsync<string>("localStorage.getItem", "catalogo_supervisores_ids");
                if (!string.IsNullOrEmpty(json))
                {
                    var ids = JsonSerializer.Deserialize<List<int>>(json);
                    supervisoresIds = ids != null ? new HashSet<int>(ids) : new HashSet<int>();
                }
                else
                {
                    supervisoresIds = new HashSet<int>();
                    if (EmpleadosActivosMaster != null)
                    {
                        foreach (var emp in EmpleadosActivosMaster)
                        {
                            string nombre = emp.NombreCompleto ?? emp.NombreCorto ?? "";
                            if (nombre.Contains("SUPERVISOR", StringComparison.OrdinalIgnoreCase) || nombre.Contains("SUPERVISORA", StringComparison.OrdinalIgnoreCase))
                            {
                                supervisoresIds.Add(emp.IdNomina);
                            }
                        }
                    }
                    if (supervisoresIds.Any())
                    {
                        await GuardarSupervisoresConfig();
                    }
                }
            }
            catch
            {
                supervisoresIds = new HashSet<int>();
            }
        }

        protected async Task GuardarSupervisoresConfig()
        {
            try
            {
                supervisoresIds = new HashSet<int>(ListaEmpleadosSupervisores.Where(x => x.EsSupervisor).Select(x => x.IdEmpleado));
                string json = JsonSerializer.Serialize(supervisoresIds.ToList());
                await JS.InvokeVoidAsync("localStorage.setItem", "catalogo_supervisores_ids", json);

                Snackbar.Add("Catálogo de supervisores guardado exitosamente.", Severity.Success);
                mostrarModalSupervisores = false;
                AplicarFiltrosYTotales();
            }
            catch (Exception ex)
            {
                Snackbar.Add("Error al guardar supervisores: " + ex.Message, Severity.Error);
            }
        }

        protected bool EsSupervisor(ReporteCierreMarcadasDetalle item)
        {
            if (item == null) return false;
            return ConciliacionSinsaStrategy.EsSupervisor(item, supervisoresIds);
        }

        protected async Task AbrirModalSupervisores()
        {
            isloading = true;
            StateHasChanged();
            try
            {
                await CargarSupervisoresConfig();

                var items = new List<EmpleadoSupervisorItem>();

                if (EmpleadosActivosMaster != null && EmpleadosActivosMaster.Any())
                {
                    foreach (var emp in EmpleadosActivosMaster)
                    {
                        int id = emp.IdNomina;
                        string nombre = !string.IsNullOrWhiteSpace(emp.NombreCompleto) ? emp.NombreCompleto : (!string.IsNullOrWhiteSpace(emp.NombreCorto) ? emp.NombreCorto : $"Empleado #{id}");
                        bool isSelected = supervisoresIds.Contains(id);

                        items.Add(new EmpleadoSupervisorItem
                        {
                            IdEmpleado = id,
                            Nombre = nombre,
                            Area = !string.IsNullOrEmpty(emp.NoCedula) ? $"Cédula: {emp.NoCedula}" : "Empleado Activo",
                            TipoEmpleado = emp.ActivoInss ? "INSS Activo" : "Nómina",
                            EsSupervisor = isSelected
                        });
                    }
                }

                if (DatosCierreRaw != null && DatosCierreRaw.Any())
                {
                    foreach (var row in DatosCierreRaw)
                    {
                        int id = row.id_empleado;
                        if (!items.Any(x => x.IdEmpleado == id))
                        {
                            bool isSelected = supervisoresIds.Contains(id);
                            items.Add(new EmpleadoSupervisorItem
                            {
                                IdEmpleado = id,
                                Nombre = row.nombre_empleado ?? $"Empleado #{id}",
                                Area = row.area_nombre ?? "N/A",
                                TipoEmpleado = row.tipo_empleado ?? "Reporte",
                                EsSupervisor = isSelected
                            });
                        }
                    }
                }

                ListaEmpleadosSupervisores = items.OrderByDescending(x => x.EsSupervisor).ThenBy(x => x.Nombre).ToList();
                _searchSupervisor = "";
                mostrarModalSupervisores = true;
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Error al abrir catálogo de supervisores: {ex.Message}", Severity.Error);
            }
            finally
            {
                isloading = false;
                StateHasChanged();
            }
        }

        protected void MarcarTodosSupervisores()
        {
            foreach (var item in FilteredSupervisoresList) item.EsSupervisor = true;
        }

        protected void DesmarcarTodosSupervisores()
        {
            foreach (var item in FilteredSupervisoresList) item.EsSupervisor = false;
        }

        protected async Task CargarReglasConfig()
        {
            try
            {
                string? json = await JS.InvokeAsync<string>("localStorage.getItem", "config_reglas_cobro_horas");
                if (!string.IsNullOrEmpty(json))
                {
                    var config = JsonSerializer.Deserialize<ReglasCobroConfig>(json);
                    if (config != null)
                    {
                        ReglasConfig = config;
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error al cargar config_reglas_cobro_horas: " + ex.Message);
            }
            ReglasConfig = new ReglasCobroConfig();
        }

        protected string ReglasResumenTexto
        {
            get
            {
                if (!ReglasConfig.AplicarReglas) return "⚙️ Marcación Real (Sin reglas de cobro)";
                if (DatosCierre == null || !DatosCierre.Any()) return "⚖️ Reglas de Cobro Activas";

                var reglasDistintas = DatosCierre
                    .Select(x => (x.ReglaAplicada ?? string.Empty).Split('(')[0].Trim())
                    .Where(r => !string.IsNullOrWhiteSpace(r) && r != "Estándar" && r != "Feriado" && r != "Feriado Oficial" && r != "Marcación Real")
                    .Distinct()
                    .Take(4)
                    .ToList();

                if (reglasDistintas.Any())
                {
                    return $"⚖️ Reglas Especiales: {string.Join(" | ", reglasDistintas)}";
                }

                return "⚖️ Reglas Estándar (Jornada base 8h)";
            }
        }

        protected int modalOperacionId = 0;
        protected string NombreOperacionModal =>
            PayLoadOper.FirstOrDefault(x => x.id == modalOperacionId)?.nombre ?? (modalOperacionId > 0 ? $"Operación #{modalOperacionId}" : "Seleccione Operación");

        protected List<Modelo.Entidades.Operaciones.ReglaCobroClienteDto> ReglasCliente = new();
        protected Modelo.Entidades.Operaciones.ReglaCobroClienteDto editingRegla = new();
        protected bool cargandoReglas = false;
        protected bool guardandoRegla = false;
        protected List<Combos> ListaCargosHr = new();
        protected bool permitirCargoManual = false;

        protected async Task CargarCargosHr()
        {
            if (ListaCargosHr != null && ListaCargosHr.Any()) return;
            try
            {
                var res = await OdooService.GetHrJobs();
                if (res != null && res.Model != null)
                {
                    ListaCargosHr = res.Model.OrderBy(x => x.nombre).ToList();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al cargar cargos hr_job: {ex.Message}");
            }
        }

        protected async Task AbrirModalReglas()
        {
            if (operacionId > 0)
            {
                modalOperacionId = operacionId;
            }
            else if (PayLoadOper != null && PayLoadOper.Any())
            {
                var glacial = PayLoadOper.FirstOrDefault(x => x.id == 28 || (x.nombre != null && x.nombre.Contains("Glacial", StringComparison.OrdinalIgnoreCase)));
                modalOperacionId = glacial?.id ?? PayLoadOper.First().id;
            }
            else
            {
                modalOperacionId = 0;
            }

            LimpiarFormularioEdicion();
            mostrarModalReglas = true;
            StateHasChanged();

            await CargarCargosHr();

            if (modalOperacionId > 0)
            {
                await CargarReglasDeOperacion(modalOperacionId);
            }
        }

        protected async Task OnModalOperacionChanged(ChangeEventArgs e)
        {
            if (int.TryParse(e.Value?.ToString(), out int opId))
            {
                modalOperacionId = opId;
                LimpiarFormularioEdicion();
                if (modalOperacionId > 0)
                {
                    await CargarReglasDeOperacion(modalOperacionId);
                }
                else
                {
                    ReglasCliente.Clear();
                    StateHasChanged();
                }
            }
        }

        protected async Task CargarReglasDeOperacion(int opId)
        {
            cargandoReglas = true;
            StateHasChanged();
            try
            {
                var res = await OdooService.GetReglasCobroCliente(opId);
                ReglasCliente = res.Model?.OrderBy(x => x.Orden).ThenBy(x => x.Id).ToList() ?? new();
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Error al cargar reglas: {ex.Message}", Severity.Error);
                ReglasCliente = new();
            }
            finally
            {
                cargandoReglas = false;
                StateHasChanged();
            }
        }

        protected void LimpiarFormularioEdicion()
        {
            bool esWalmartOLasCondes = modalOperacionId == 4 || modalOperacionId == 5;
            editingRegla = new Modelo.Entidades.Operaciones.ReglaCobroClienteDto
            {
                Id = 0,
                OperacionId = modalOperacionId,
                NombreRegla = esWalmartOLasCondes ? "Horario 07:00-17:30 (Máx. 8h Ord. / Resto Extra)" : "",
                CargoPatron = esWalmartOLasCondes ? "*" : "",
                TipoRegla = esWalmartOLasCondes ? "DOMINGO_SIEMPRE_EXTRA" : "MONTACARGA_12H",
                HorasNormales = esWalmartOLasCondes ? 8.00m : 12.00m,
                HorasExtrasBase = 0.00m,
                HorasBaseTurno = esWalmartOLasCondes ? 8.00m : 12.00m,
                Activa = true,
                Orden = ReglasCliente.Count + 1
            };
            permitirCargoManual = false;
            StateHasChanged();
        }

        protected void EditarRegla(Modelo.Entidades.Operaciones.ReglaCobroClienteDto regla)
        {
            editingRegla = new Modelo.Entidades.Operaciones.ReglaCobroClienteDto
            {
                Id = regla.Id,
                OperacionId = regla.OperacionId,
                NombreRegla = regla.NombreRegla,
                CargoPatron = regla.CargoPatron,
                TipoRegla = regla.TipoRegla,
                HorasNormales = regla.HorasNormales,
                HorasExtrasBase = regla.HorasExtrasBase,
                HorasBaseTurno = regla.HorasBaseTurno,
                Activa = regla.Activa,
                Orden = regla.Orden,
                FechaRegistro = regla.FechaRegistro,
                FechaActualizacion = regla.FechaActualizacion
            };
            permitirCargoManual = false;
            StateHasChanged();
        }

        protected void OnCargoChanged(ChangeEventArgs e)
        {
            string nuevoCargo = e.Value?.ToString() ?? "";
            editingRegla.CargoPatron = nuevoCargo;

            // Si el nombre de la regla está vacío o es un nombre por defecto de regla, sugerir nombre
            if (string.IsNullOrWhiteSpace(editingRegla.NombreRegla) || editingRegla.NombreRegla.StartsWith("Regla "))
            {
                if (nuevoCargo == "*")
                {
                    editingRegla.NombreRegla = editingRegla.TipoRegla == "DOMINGO_SIEMPRE_EXTRA"
                        ? "Domingo Siempre Extra (Sin 48h)"
                        : "Regla General (Todos los cargos)";
                }
                else if (!string.IsNullOrWhiteSpace(nuevoCargo))
                {
                    editingRegla.NombreRegla = $"Regla {nuevoCargo}";
                }
            }

            // Auto-sugerir TipoRegla y horas según el cargo oficial de hr_job
            if (!string.IsNullOrWhiteSpace(nuevoCargo))
            {
                string lower = nuevoCargo.ToLower();
                if (nuevoCargo == "*" && editingRegla.TipoRegla == "DOMINGO_SIEMPRE_EXTRA")
                {
                    editingRegla.HorasNormales = 8.00m;
                    editingRegla.HorasExtrasBase = 0.00m;
                    editingRegla.HorasBaseTurno = 8.00m;
                }
                else if (lower.Contains("montacarga"))
                {
                    editingRegla.TipoRegla = "MONTACARGA_12H";
                    editingRegla.HorasNormales = 12.00m;
                    editingRegla.HorasExtrasBase = 0.00m;
                    editingRegla.HorasBaseTurno = 12.00m;
                }
                else if (lower.Contains("almacen") || lower.Contains("bodega"))
                {
                    editingRegla.TipoRegla = "NOCTURNO_EQUIVALENCIA";
                    editingRegla.HorasNormales = 8.00m;
                    editingRegla.HorasExtrasBase = 0.00m;
                    editingRegla.HorasBaseTurno = 7.00m;
                }
                else if (lower.Contains("conductor") || lower.Contains("chofer"))
                {
                    editingRegla.TipoRegla = "FIJO_DIARIO";
                    editingRegla.HorasNormales = 8.00m;
                    editingRegla.HorasExtrasBase = 0.00m;
                    editingRegla.HorasBaseTurno = 8.00m;
                }
            }
        }

        protected void OnTipoReglaChanged(ChangeEventArgs e)
        {
            string nuevoTipo = e.Value?.ToString() ?? "PERSONALIZADA";
            editingRegla.TipoRegla = nuevoTipo;
            switch (nuevoTipo)
            {
                case "REGLA_48H_SEMANAL":
                    editingRegla.HorasNormales = modalOperacionId == 23 ? 9.00m : (modalOperacionId == 27 ? 8.60m : 8.00m);
                    editingRegla.HorasExtrasBase = 0.00m;
                    editingRegla.HorasBaseTurno = (modalOperacionId == 27 || modalOperacionId == 28) ? 7.00m : 8.00m;
                    if (string.IsNullOrWhiteSpace(editingRegla.NombreRegla)) editingRegla.NombreRegla = "Regla 48h Semanal (Alineada con Nómina)";
                    if (string.IsNullOrWhiteSpace(editingRegla.CargoPatron)) editingRegla.CargoPatron = "*";
                    break;
                case "DOMINGO_SIEMPRE_EXTRA":
                    editingRegla.HorasNormales = 8.00m;
                    editingRegla.HorasExtrasBase = 0.00m;
                    editingRegla.HorasBaseTurno = 8.00m;
                    if (string.IsNullOrWhiteSpace(editingRegla.NombreRegla)) editingRegla.NombreRegla = "Domingo Siempre Extra (Sin 48h)";
                    if (string.IsNullOrWhiteSpace(editingRegla.CargoPatron)) editingRegla.CargoPatron = "*";
                    break;
                case "MONTACARGA_12H":
                    editingRegla.HorasNormales = 12.00m;
                    editingRegla.HorasExtrasBase = 0.00m;
                    editingRegla.HorasBaseTurno = 12.00m;
                    if (string.IsNullOrWhiteSpace(editingRegla.NombreRegla)) editingRegla.NombreRegla = "Operador de montacarga (12h)";
                    if (string.IsNullOrWhiteSpace(editingRegla.CargoPatron)) editingRegla.CargoPatron = "Operador de montacarga";
                    break;
                case "NOCTURNO_EQUIVALENCIA":
                    editingRegla.HorasNormales = 8.00m;
                    editingRegla.HorasExtrasBase = 0.00m;
                    editingRegla.HorasBaseTurno = 7.00m;
                    if (string.IsNullOrWhiteSpace(editingRegla.NombreRegla)) editingRegla.NombreRegla = "Operador de Almacén (Nocturno 7h -> 8h)";
                    if (string.IsNullOrWhiteSpace(editingRegla.CargoPatron)) editingRegla.CargoPatron = "Operador de almacen";
                    break;
                case "FIJO_DIARIO":
                    editingRegla.HorasNormales = 8.00m;
                    editingRegla.HorasExtrasBase = 0.00m;
                    editingRegla.HorasBaseTurno = 8.00m;
                    if (string.IsNullOrWhiteSpace(editingRegla.NombreRegla)) editingRegla.NombreRegla = "Conductor / Chofer (Fijo 8h)";
                    if (string.IsNullOrWhiteSpace(editingRegla.CargoPatron)) editingRegla.CargoPatron = "Conductor";
                    break;
                case "TOPE_DIARIO":
                    editingRegla.HorasNormales = 8.00m;
                    editingRegla.HorasExtrasBase = 0.00m;
                    editingRegla.HorasBaseTurno = 8.00m;
                    break;
                case "SINSA_MARCACION_AUTORIZADA":
                    editingRegla.HorasNormales = 8.00m;
                    editingRegla.HorasExtrasBase = 0.00m;
                    editingRegla.HorasBaseTurno = 8.00m;
                    break;
            }
        }

        protected async Task GuardarReglaFormulario()
        {
            if (modalOperacionId == 0)
            {
                Snackbar.Add("Debe seleccionar una operación primero.", Severity.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(editingRegla.NombreRegla))
            {
                Snackbar.Add("El nombre de la regla es requerido.", Severity.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(editingRegla.CargoPatron))
            {
                Snackbar.Add("Debe indicar al menos una palabra clave de cargo.", Severity.Warning);
                return;
            }

            editingRegla.OperacionId = modalOperacionId;
            guardandoRegla = true;
            StateHasChanged();

            try
            {
                var listaActualizada = ReglasCliente.ToList();
                if (editingRegla.Id > 0)
                {
                    var idx = listaActualizada.FindIndex(x => x.Id == editingRegla.Id);
                    if (idx >= 0)
                    {
                        listaActualizada[idx] = editingRegla;
                    }
                    else
                    {
                        listaActualizada.Add(editingRegla);
                    }
                }
                else
                {
                    editingRegla.Orden = listaActualizada.Count + 1;
                    listaActualizada.Add(editingRegla);
                }

                var res = await OdooService.SaveReglasCobroCliente(modalOperacionId, listaActualizada);
                if (res.Respuesta != null && res.Respuesta.ExisteError)
                {
                    Snackbar.Add($"Error al guardar en base de datos: {res.Respuesta.MensajeError}", Severity.Error);
                }
                else
                {
                    Snackbar.Add(editingRegla.Id > 0 ? "Regla actualizada en base de datos con éxito." : "Regla creada y guardada en base de datos con éxito.", Severity.Success);
                    await CargarReglasDeOperacion(modalOperacionId);
                    LimpiarFormularioEdicion();

                    if (modalOperacionId == operacionId && DatosCierreRaw != null && DatosCierreRaw.Any())
                    {
                        await ConsultarReporte();
                    }
                }
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Error: {ex.Message}", Severity.Error);
            }
            finally
            {
                guardandoRegla = false;
                StateHasChanged();
            }
        }

        protected async Task EliminarReglaDeGrilla(Modelo.Entidades.Operaciones.ReglaCobroClienteDto regla)
        {
            if (modalOperacionId == 0) return;

            guardandoRegla = true;
            StateHasChanged();
            try
            {
                var lista = ReglasCliente.Where(x => x.Id != regla.Id && x != regla).ToList();
                var res = await OdooService.SaveReglasCobroCliente(modalOperacionId, lista);
                if (res.Respuesta != null && res.Respuesta.ExisteError)
                {
                    Snackbar.Add($"Error al eliminar regla: {res.Respuesta.MensajeError}", Severity.Error);
                }
                else
                {
                    Snackbar.Add("Regla eliminada de la base de datos.", Severity.Success);
                    if (editingRegla.Id == regla.Id)
                    {
                        LimpiarFormularioEdicion();
                    }
                    await CargarReglasDeOperacion(modalOperacionId);

                    if (modalOperacionId == operacionId && DatosCierreRaw != null && DatosCierreRaw.Any())
                    {
                        await ConsultarReporte();
                    }
                }
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Error al eliminar: {ex.Message}", Severity.Error);
            }
            finally
            {
                guardandoRegla = false;
                StateHasChanged();
            }
        }

        protected void CalcularHorasCobrables(ReporteCierreMarcadasDetalle item)
        {
            if (item == null) return;

            // Si las reglas de cobro están desactivadas por el toggle, mostramos marcación real
            if (!ReglasConfig.AplicarReglas)
            {
                item.HorasNormalesCobrables = item.horas_totales;
                item.HorasExtrasCobrables = item.horas_extras;
                item.ReglaAplicada = "Marcación Real";
                return;
            }

            // Restaurar valores pre-calculados desde PostgreSQL vía LEFT JOIN LATERAL (incluso tras alternar el toggle)
            if (!string.IsNullOrWhiteSpace(item.ReglaAplicadaDb) && item.ReglaAplicadaDb != "Marcación Real")
            {
                item.HorasNormalesCobrables = item.HorasNormalesDb;
                item.HorasExtrasCobrables = item.HorasExtrasDb;
                item.ReglaAplicada = item.ReglaAplicadaDb;
                return;
            }

            // Si ya vino pre-calculado directamente en el objeto
            if (!string.IsNullOrWhiteSpace(item.ReglaAplicada) && item.ReglaAplicada != "Marcación Real")
            {
                return;
            }

            bool esNocturnoCruce = !string.IsNullOrEmpty(item.entrada_movimiento)
                && !string.IsNullOrEmpty(item.salida_movimiento)
                && string.Compare(item.entrada_movimiento, "17:00") >= 0
                && string.Compare(item.salida_movimiento, item.entrada_movimiento) < 0;

            // Fallback estándar si viniera sin pre-cálculo
            // Si todas las horas están en extras (horas_totales = 0 y horas_extras > 0), es feriado en día diferente de domingo: 100% extras
            if (item.horas_totales == 0 && item.horas_extras > 0 && item.fecha_asistencia.DayOfWeek != DayOfWeek.Sunday)
            {
                decimal extrasFeriado = item.horas_extras;
                if (esNocturnoCruce && extrasFeriado >= 13.0m)
                {
                    extrasFeriado -= 1.0m;
                }
                item.HorasNormalesCobrables = 0.0m;
                item.HorasExtrasCobrables = extrasFeriado;
                item.ReglaAplicada = "Feriado";
                return;
            }

            // Fallback para WalMart (4) y Las Condes (5): Domingos siempre 100% extras (sin regla de 48h)
            if ((operacionId == 4 || operacionId == 5) && item.fecha_asistencia.DayOfWeek == DayOfWeek.Sunday)
            {
                item.HorasNormalesCobrables = 0.0m;
                item.HorasExtrasCobrables = item.horas_totales + item.horas_extras;
                item.ReglaAplicada = "Domingo Extra (100% Extras)";
                return;
            }

            // Si es domingo, trabajan por turnos y las horas registradas en extras representan su jornada de turno
            decimal ht = (item.fecha_asistencia.DayOfWeek == DayOfWeek.Sunday && item.horas_totales == 0)
                ? item.horas_extras
                : item.horas_totales;
            decimal he = (item.fecha_asistencia.DayOfWeek == DayOfWeek.Sunday && item.horas_totales == 0)
                ? 0.0m
                : item.horas_extras;

            if (ht >= 8.0m)
            {
                item.HorasNormalesCobrables = 8.0m;
                item.HorasExtrasCobrables = he + (ht - 8.0m);
            }
            else
            {
                item.HorasNormalesCobrables = ht;
                item.HorasExtrasCobrables = he;
            }
            item.ReglaAplicada = "Estándar";
        }

        protected void AplicarFiltrosYTotales()
        {
            if (excluirSupervisores)
            {
                DatosCierre = DatosCierreRaw.Where(x => !EsSupervisor(x)).ToList();
            }
            else
            {
                DatosCierre = DatosCierreRaw.ToList();
            }

            foreach (var item in DatosCierre)
            {
                CalcularHorasCobrables(item);
            }

            if (ReglasConfig.ModoAgrupacion == "AreaCargo")
            {
                ResumenPorArea = DatosCierre
                    .GroupBy(x => new
                    {
                        Area = string.IsNullOrWhiteSpace(x.area_nombre) ? "SIN ÁREA" : x.area_nombre.Trim(),
                        Cargo = string.IsNullOrWhiteSpace(x.cargo) ? "SIN CARGO" : x.cargo.Trim(),
                        Turno = "CONSOLIDADO"
                    })
                    .Select(g => new ConsolidadoCierre
                    {
                        Area = g.Key.Area,
                        Cargo = g.Key.Cargo,
                        Turno = g.Key.Turno,
                        FechaMin = g.Min(x => x.fecha_asistencia),
                        FechaMax = g.Max(x => x.fecha_asistencia),
                        DiasLaborados = g.Select(x => x.fecha_asistencia.Date).Distinct().Count(),
                        TotalHoras = g.Sum(x => x.HorasNormalesCobrables),
                        TotalExtras = g.Sum(x => x.HorasExtrasCobrables),
                        TotalHorasReales = g.Sum(x => x.horas_totales),
                        TotalExtrasReales = g.Sum(x => x.horas_extras),
                        TotalColaboradores = g.Select(x => x.id_empleado).Distinct().Count()
                    })
                    .OrderBy(x => x.Area)
                    .ThenBy(x => x.Cargo)
                    .ToList();
            }
            else
            {
                ResumenPorArea = DatosCierre
                    .GroupBy(x => new
                    {
                        Area = string.IsNullOrWhiteSpace(x.area_nombre) ? "SIN ÁREA" : x.area_nombre.Trim(),
                        Cargo = string.IsNullOrWhiteSpace(x.cargo) ? "SIN CARGO" : x.cargo.Trim(),
                        Turno = string.IsNullOrWhiteSpace(x.Turno) ? "SIN TURNO" : x.Turno.Trim()
                    })
                    .Select(g => new ConsolidadoCierre
                    {
                        Area = g.Key.Area,
                        Cargo = g.Key.Cargo,
                        Turno = g.Key.Turno,
                        FechaMin = g.Min(x => x.fecha_asistencia),
                        FechaMax = g.Max(x => x.fecha_asistencia),
                        DiasLaborados = g.Select(x => x.fecha_asistencia.Date).Distinct().Count(),
                        TotalHoras = g.Sum(x => x.HorasNormalesCobrables),
                        TotalExtras = g.Sum(x => x.HorasExtrasCobrables),
                        TotalHorasReales = g.Sum(x => x.horas_totales),
                        TotalExtrasReales = g.Sum(x => x.horas_extras),
                        TotalColaboradores = g.Select(x => x.id_empleado).Distinct().Count()
                    })
                    .OrderBy(x => x.Area)
                    .ThenBy(x => x.Cargo)
                    .ThenBy(x => x.Turno)
                    .ToList();
            }

            StateHasChanged();
        }

        public static bool TryParseHora(string? str, out TimeSpan time)
        {
            time = TimeSpan.Zero;
            if (string.IsNullOrWhiteSpace(str)) return false;
            str = str.Trim();
            if (TimeSpan.TryParse(str, out time)) return true;
            if (DateTime.TryParse(str, out var dt))
            {
                time = dt.TimeOfDay;
                return true;
            }
            return false;
        }

        public static string DeterminarTurnoSegunLeyNicaragua(string? entradaStr, string? salidaStr)
        {
            if (!TryParseHora(entradaStr, out var entrada) || !TryParseHora(salidaStr, out var salida))
            {
                return "Sin Turno";
            }

            if (entrada == salida)
            {
                return "Sin Turno";
            }

            int startMinutes = (int)entrada.TotalMinutes;
            int endMinutes = (int)salida.TotalMinutes;

            if (endMinutes <= startMinutes)
            {
                endMinutes += 1440; // Cruza la medianoche
            }

            int totalMinutes = endMinutes - startMinutes;
            if (totalMinutes <= 0 || totalMinutes > 1440 * 2) return "Sin Turno";

            int diurnos = 0;
            int nocturnos = 0;

            for (int m = startMinutes; m < endMinutes; m++)
            {
                int minDelDia = m % 1440;
                // Código del Trabajo de Nicaragua (Ley N° 185):
                // Art. 51: Jornada diurna es la que se ejecuta entre las 06:00 y las 20:00 (360 a 1200 minutos).
                // Art. 52: Jornada nocturna es la que se ejecuta entre las 20:00 y las 06:00 del día siguiente.
                if (minDelDia >= 360 && minDelDia < 1200)
                {
                    diurnos++;
                }
                else
                {
                    nocturnos++;
                }
            }

            // Art. 51: Diurno completo
            if (nocturnos == 0)
            {
                return "Diurno";
            }

            // Art. 52: Nocturno completo
            if (diurnos == 0)
            {
                return "Nocturno";
            }

            // Art. 53: Mixto
            // "siempre que el período nocturno sea menor de tres horas y media (210 minutos).
            // Si en la jornada mixta se laboran tres horas y media o más en el período nocturno,
            // se reputará trabajo nocturno para todos los efectos legales."
            if (nocturnos >= 210)
            {
                return "Nocturno";
            }

            return "Mixto";
        }

        protected int CantidadSupervisoresConfigurados => supervisoresIds.Count;
        protected int CantidadMarcacionesExcluidas => DatosCierreRaw.Count(EsSupervisor);
        protected int TotalConAutorizacionHe => DatosCierre?.Count(x => x.HorasExtrasAutorizadas > 0 || !string.IsNullOrWhiteSpace(x.EstadoAutorizacionHe)) ?? 0;

        protected async Task ImprimirBoletasHePeriodo()
        {
            if (operacionId <= 0) return;
            isloading = true;
            StateHasChanged();
            try
            {
                DateTime ini = esRango ? (fchaInicio?.Date ?? DateTime.Today.AddDays(-30)) : new DateTime(anio, mes, 1);
                DateTime fin = esRango ? (fchaFin?.Date ?? DateTime.Today) : new DateTime(anio, mes, DateTime.DaysInMonth(anio, mes));
                var resp = await OdooService.GetAutorizacionesHorasExtras(ini, fin, operacionId, incluirFirmas: true);
                var boletas = resp?.Model?.ToList() ?? new List<AutorizacionHorasExtrasDto>();
                if (!boletas.Any())
                {
                    Snackbar.Add("No se encontraron boletas de horas extras con firma en el período consultado.", Severity.Info);
                    return;
                }

                string html = BsOperaciones.Pages.Operaciones.MovimientosPersonal.BoletaAutorizacionHeHelper.ConstruirHtmlLoteBoletas(boletas);
                await JS.InvokeVoidAsync("signaturePadInterop.printHtmlWindow", $"Boletas Horas Extras - {ini:dd/MM/yyyy} al {fin:dd/MM/yyyy}", html);
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Error al imprimir boletas: {ex.Message}", Severity.Error);
            }
            finally
            {
                isloading = false;
                StateHasChanged();
            }
        }

        protected async Task ExportarExcelCompleto()
        {
            if (DatosCierre == null || !DatosCierre.Any()) return;

            isloading = true;
            StateHasChanged();
            await Task.Delay(50);
            try
            {
                var consolidadoExport = ResumenPorArea.Select(x => new
                {
                    x.Area,
                    x.Cargo,
                    x.Turno,
                    Desde = x.FechaMin.ToString("yyyy-MM-dd"),
                    Hasta = x.FechaMax.ToString("yyyy-MM-dd"),
                    Días = x.DiasLaborados,
                    Personal = x.TotalColaboradores,
                    Horas_Cobrables = x.TotalHoras,
                    Extras_Cobrables = x.TotalExtras,
                    Total_Cobrable = x.TotalHoras + x.TotalExtras,
                    Horas_Marcadas_Reales = x.TotalHorasReales,
                    Extras_Marcadas_Reales = x.TotalExtrasReales
                }).ToList();

                var detalleExport = DatosCierre.Select(x => new
                {
                    x.Semana,
                    Rango_Semana = x.RangoSemana,
                    Fecha = x.fecha_asistencia.ToString("yyyy-MM-dd"),
                    Área = x.area_nombre,
                    Cargo = x.cargo,
                    x.Turno,
                    ID = x.id_empleado,
                    Nombre = x.nombre_empleado,
                    Entrada = x.entrada_movimiento,
                    Salida = x.salida_movimiento,
                    Horas_Laboradas = x.HorasLaboradas,
                    Horas_Marcadas = x.horas_totales,
                    Extras_Marcadas = x.horas_extras,
                    Horas_Cobrables = x.HorasNormalesCobrables,
                    Extras_Cobrables = x.HorasExtrasCobrables,
                    Tarea_HE_Autorizada = x.TareasHeAutorizadas,
                    Total_Cobrable = x.HorasNormalesCobrables + x.HorasExtrasCobrables,
                    Regla_Aplicada = x.ReglaAplicada,
                    Estado_Autorizacion_HE = string.IsNullOrWhiteSpace(x.EstadoAutorizacionHe) ? "N/A" : x.EstadoAutorizacionHe,
                    Horas_Extras_Autorizadas = x.HorasExtrasAutorizadas,
                    Ticket_Autorizacion = !string.IsNullOrWhiteSpace(x.TareasHeAutorizadas)
                        ? x.TareasHeAutorizadas
                        : (x.TicketAutorizacionId.HasValue ? $"#{x.TicketAutorizacionId.Value}" : ""),
                    Autorizado_Por = x.AutorizadoPor
                }).ToList();

                var request = new MultiSheetExcelRequest
                {
                    Hojas = new List<ExcelRequest>
                    {
                        new ExcelRequest { Hoja = "Consolidado por Area", Datos = Modelo.Validaciones.Util.ToDictionaryList(consolidadoExport), IncludeHeader = true },
                        new ExcelRequest { Hoja = "Detalle de Marcaciones", Datos = Modelo.Validaciones.Util.ToDictionaryList(detalleExport), IncludeHeader = true }
                    }
                };

                var response = await OdooService.GenerateExcel(request);
                if (!response.Respuesta.ExisteError && response.Model != null)
                {
                    string base64File = response.Model.File;
                    string cliente = PayLoadOper.FirstOrDefault(x => x.id == operacionId)?.nombre ?? "Reporte";
                    string fchaStr = DateTime.Now.ToString("ddMMyy");
                    await JS.InvokeVoidAsync("downloadFile", "application/xlsx", base64File, $"Cierre_{cliente.Replace(" ", "_")}_{fchaStr}.xlsx");
                    Snackbar.Add("Excel generado con éxito", Severity.Success);
                }
                else
                {
                    Snackbar.Add("Error al generar Excel: " + response.Respuesta.MensajeError, Severity.Error);
                }
            }
            catch (Exception ex)
            {
                Snackbar.Add("Error al exportar: " + ex.Message, Severity.Error);
            }
            finally
            {
                isloading = false;
            }
        }

        protected static DateTime ObtenerInicioSemana(DateTime fecha, bool domingoASabado)
        {
            if (domingoASabado)
            {
                int diffDom = (int)fecha.DayOfWeek; // Sunday = 0
                return fecha.Date.AddDays(-diffDom);
            }
            int diffLun = (7 + (fecha.DayOfWeek - DayOfWeek.Monday)) % 7;
            return fecha.Date.AddDays(-diffLun);
        }

        protected static decimal CalcularHorasEfectivasFila(string? entradaStr, string? salidaStr, decimal horasTotales, decimal horasExtras)
        {
            decimal suma = horasTotales + horasExtras;
            if (TryParseHora(entradaStr, out var ent) && TryParseHora(salidaStr, out var sal) && ent != sal)
            {
                double spanHoras = (sal - ent).TotalHours;
                if (spanHoras <= 0) spanHoras += 24.0;
                decimal reloj = Math.Round((decimal)spanHoras, 2);
                if (reloj > 0 && suma > reloj)
                {
                    return reloj;
                }
            }
            return Math.Round(suma, 2);
        }

        public static string DeterminarTurnoOperativo(int opId, string? entradaStr, string? salidaStr, string? reglaAplicada = null)
        {
            if (!string.IsNullOrWhiteSpace(reglaAplicada)
                && (reglaAplicada.Contains("Nocturno", StringComparison.OrdinalIgnoreCase)
                    || reglaAplicada.Contains("Noct.", StringComparison.OrdinalIgnoreCase)))
            {
                return "Nocturno";
            }

            if (TryParseHora(entradaStr, out var ent) && TryParseHora(salidaStr, out var sal) && ent != sal)
            {
                double startMin = ent.TotalMinutes;
                double endMin = sal.TotalMinutes;
                if (endMin <= startMin) endMin += 1440.0;

                // En operaciones con turno vespertino/nocturno equivalente (Pepsi 14:30-22:30, Glacial 15:00-22:00)
                if ((opId == 27 || opId == 28) && startMin >= 780.0)
                {
                    return "Nocturno";
                }

                // Si inicia entre 04:00 y 12:00 y cumple >= 8h antes de las 20:00, es turno Diurno (aunque extienda horas extras de noche)
                double minAntes20 = Math.Min(endMin, 1200.0) - startMin;
                if ((startMin >= 240.0 && startMin <= 720.0 && minAntes20 >= 480.0)
                    || (startMin >= 360.0 && endMin <= 1200.0))
                {
                    return "Diurno";
                }
            }
            return DeterminarTurnoSegunLeyNicaragua(entradaStr, salidaStr);
        }

        private static readonly Regex _regexTicketHe = new(@"#(\d{4,})", RegexOptions.Compiled);

        public static List<int> ExtraerTicketsHeAutorizadas(string? tareasHeAutorizadas, int? ticketAutorizacionId, string? reglaAplicada)
        {
            var ids = new List<int>();
            if (!string.IsNullOrWhiteSpace(tareasHeAutorizadas))
            {
                foreach (Match m in _regexTicketHe.Matches(tareasHeAutorizadas))
                {
                    if (int.TryParse(m.Groups[1].Value, out int tid) && tid > 0 && !ids.Contains(tid))
                    {
                        ids.Add(tid);
                    }
                }
            }

            if (ticketAutorizacionId.HasValue && ticketAutorizacionId.Value > 0 && !ids.Contains(ticketAutorizacionId.Value))
            {
                ids.Add(ticketAutorizacionId.Value);
            }

            if (!ids.Any() && !string.IsNullOrWhiteSpace(reglaAplicada) && reglaAplicada.Contains("H.E. Autorizada", StringComparison.OrdinalIgnoreCase))
            {
                foreach (Match m in _regexTicketHe.Matches(reglaAplicada))
                {
                    if (int.TryParse(m.Groups[1].Value, out int tid) && tid > 0 && !ids.Contains(tid))
                    {
                        ids.Add(tid);
                    }
                }
            }

            return ids;
        }

        protected Func<ConsolidadoCierre, bool> _filterMaestro => x => string.IsNullOrWhiteSpace(_searchMaestro) ||
            (x.Area != null && x.Area.Contains(_searchMaestro, StringComparison.OrdinalIgnoreCase)) ||
            (x.Cargo != null && x.Cargo.Contains(_searchMaestro, StringComparison.OrdinalIgnoreCase)) ||
            (x.Turno != null && x.Turno.Contains(_searchMaestro, StringComparison.OrdinalIgnoreCase));
        protected Func<ReporteCierreMarcadasDetalle, bool> _filterDetalle => x => string.IsNullOrWhiteSpace(_searchDetalle) ||
            (x.Semana != null && x.Semana.Contains(_searchDetalle, StringComparison.OrdinalIgnoreCase)) ||
            (x.nombre_empleado != null && x.nombre_empleado.Contains(_searchDetalle, StringComparison.OrdinalIgnoreCase)) ||
            (x.cargo != null && x.cargo.Contains(_searchDetalle, StringComparison.OrdinalIgnoreCase)) ||
            (x.Turno != null && x.Turno.Contains(_searchDetalle, StringComparison.OrdinalIgnoreCase)) ||
            (x.area_nombre != null && x.area_nombre.Contains(_searchDetalle, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrWhiteSpace(x.AutorizadoPor) && x.AutorizadoPor.Contains(_searchDetalle, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrWhiteSpace(x.TareasHeAutorizadas) && x.TareasHeAutorizadas.Contains(_searchDetalle, StringComparison.OrdinalIgnoreCase)) ||
            (x.TicketAutorizacionId.HasValue && x.TicketAutorizacionId.Value.ToString().Contains(_searchDetalle));
    }
}
