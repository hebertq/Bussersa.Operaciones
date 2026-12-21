using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using MediatR;
using Modelo.ClasesGenericas;
using Modelo.Entidades.Entradas.Odoo;
using Modelo.Entidades.Operaciones;
using BsOperaciones.Application.Features.Odoo.Queries;
using BsOperaciones.Application.Features.Odoo.Command;

namespace BsOperaciones.Pages.Operaciones
{
    public partial class RotacionTurnos : ComponentBase
    {
        [Inject] private IMediator Mediator { get; set; } = default!;
        [Inject] private ISnackbar Snackbar { get; set; } = default!;
        [Inject] private IDialogService DialogService { get; set; } = default!;

        private List<Combos> OperacionesList { get; set; } = new();
        private int? SelectedOperacionId { get; set; }

        private int _selectedCantidadTurnos = 2;
        private int SelectedCantidadTurnos
        {
            get => _selectedCantidadTurnos;
            set
            {
                if (_selectedCantidadTurnos != value)
                {
                    _selectedCantidadTurnos = value;
                    OnCantidadTurnosChanged();
                }
            }
        }

        private DateTime? _selectedMonday;
        private DateTime? SelectedMonday
        {
            get => _selectedMonday;
            set
            {
                if (_selectedMonday != value)
                {
                    _selectedMonday = value.HasValue ? GetMonday(value.Value) : null;
                    if (_selectedMonday.HasValue && SelectedOperacionId.HasValue)
                    {
                        _ = LoadWeekSchedule(_selectedMonday.Value);
                    }
                }
            }
        }

        private bool IsLoading { get; set; } = false;
        private ProgramacionTurnoDto? _draggedItem;
        private string? _hoveredDropZone;

        // Single unifed collection for all employees in the screen
        private List<ProgramacionTurnoDto> AllRotationItems { get; set; } = new();

        // Horario configurado por turno (Entrada / Salida)
        private Dictionary<string, (string Entrada, string Salida)> ShiftSchedules { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        private (string Entrada, string Salida) GetDefaultScheduleForShift(string shiftName)
        {
            var opName = OperacionesList.FirstOrDefault(o => o.id == SelectedOperacionId)?.nombre ?? string.Empty;
            bool isPepsi = SelectedOperacionId == 27 || opName.Contains("Pepsi", StringComparison.OrdinalIgnoreCase) || opName.Contains("CBC", StringComparison.OrdinalIgnoreCase);
            bool isGlacial = SelectedOperacionId == 28 || opName.Contains("Glacial", StringComparison.OrdinalIgnoreCase);

            if (isPepsi)
            {
                if (string.Equals(shiftName, "Nocturno", StringComparison.OrdinalIgnoreCase) || string.Equals(shiftName, "Noche", StringComparison.OrdinalIgnoreCase))
                    return ("14:30", "22:30");
                if (string.Equals(shiftName, "Tarde", StringComparison.OrdinalIgnoreCase))
                    return ("14:30", "22:30");
                return ("07:00", "16:36");
            }

            if (isGlacial)
            {
                if (string.Equals(shiftName, "Nocturno", StringComparison.OrdinalIgnoreCase) || string.Equals(shiftName, "Noche", StringComparison.OrdinalIgnoreCase))
                    return ("15:00", "22:00");
                return ("07:00", "16:00");
            }

            if (string.Equals(shiftName, "Nocturno", StringComparison.OrdinalIgnoreCase) || string.Equals(shiftName, "Noche", StringComparison.OrdinalIgnoreCase))
                return ("22:00", "06:00");
            if (string.Equals(shiftName, "Tarde", StringComparison.OrdinalIgnoreCase))
                return ("14:00", "22:00");
            if (string.Equals(shiftName, "Mañana", StringComparison.OrdinalIgnoreCase))
                return ("06:00", "14:00");

            return ("07:00", "16:00");
        }

        private void EnsureShiftSchedulesInitialized()
        {
            foreach (var shiftName in GetShiftNames())
            {
                if (!ShiftSchedules.TryGetValue(shiftName, out var cur) || string.IsNullOrWhiteSpace(cur.Entrada) || string.IsNullOrWhiteSpace(cur.Salida))
                {
                    ShiftSchedules[shiftName] = GetDefaultScheduleForShift(shiftName);
                }
            }
        }

        private string GetShiftEntrada(int index)
        {
            var names = GetShiftNames();
            if (index < 0 || index >= names.Count) return "07:00";
            string shiftName = names[index];
            if (!ShiftSchedules.TryGetValue(shiftName, out var s) || string.IsNullOrWhiteSpace(s.Entrada))
            {
                s = GetDefaultScheduleForShift(shiftName);
                ShiftSchedules[shiftName] = s;
            }
            return s.Entrada;
        }

        private string GetShiftSalida(int index)
        {
            var names = GetShiftNames();
            if (index < 0 || index >= names.Count) return "16:00";
            string shiftName = names[index];
            if (!ShiftSchedules.TryGetValue(shiftName, out var s) || string.IsNullOrWhiteSpace(s.Salida))
            {
                s = GetDefaultScheduleForShift(shiftName);
                ShiftSchedules[shiftName] = s;
            }
            return s.Salida;
        }

        private void SetShiftEntrada(int index, string? value)
        {
            var names = GetShiftNames();
            if (index < 0 || index >= names.Count || string.IsNullOrWhiteSpace(value)) return;
            string shiftName = names[index];
            string salida = GetShiftSalida(index);
            ShiftSchedules[shiftName] = (value.Trim(), salida);
            SyncSchedulesForShifts();
            StateHasChanged();
        }

        private void SetShiftSalida(int index, string? value)
        {
            var names = GetShiftNames();
            if (index < 0 || index >= names.Count || string.IsNullOrWhiteSpace(value)) return;
            string shiftName = names[index];
            string entrada = GetShiftEntrada(index);
            ShiftSchedules[shiftName] = (entrada, value.Trim());
            SyncSchedulesForShifts();
            StateHasChanged();
        }

        private void SyncSchedulesForShifts()
        {
            EnsureShiftSchedulesInitialized();
            foreach (var item in AllRotationItems)
            {
                if (string.IsNullOrWhiteSpace(item.Turno))
                {
                    item.HoraEntrada = string.Empty;
                    item.HoraSalida = string.Empty;
                }
                else if (ShiftSchedules.TryGetValue(item.Turno, out var sched))
                {
                    item.HoraEntrada = sched.Entrada;
                    item.HoraSalida = sched.Salida;
                }
            }
        }

        private void RefreshDropContainer()
        {
            AllRotationItems = AllRotationItems.ToList();
            StateHasChanged();
        }

        private void OnDragStart(ProgramacionTurnoDto item)
        {
            _draggedItem = item;
        }

        private void OnDragEnd()
        {
            _draggedItem = null;
            _hoveredDropZone = null;
        }

        private void OnDragEnterZone(string zoneId)
        {
            if (_draggedItem != null && _hoveredDropZone != zoneId)
            {
                _hoveredDropZone = zoneId;
            }
        }

        private void OnDropToZone(string targetZone)
        {
            var item = _draggedItem;
            _draggedItem = null;
            _hoveredDropZone = null;
            if (item == null) return;

            ApplyItemToZone(item, targetZone);
        }

        private string GetDropZoneStyle(string zoneId, bool isSupervisorZone, int minHeightPx = 64, int maxHeightPx = 0)
        {
            bool isHovered = _draggedItem != null && _hoveredDropZone == zoneId;
            string border = isSupervisorZone
                ? (isHovered ? "2px dashed #d97706" : "1px dashed #f59e0b")
                : (isHovered ? "2px dashed #2563eb" : "1px dashed #cbd5e1");
            string bg = isSupervisorZone
                ? (isHovered ? "rgba(245, 158, 11, 0.12)" : "rgba(245, 158, 11, 0.03)")
                : (isHovered ? "rgba(37, 99, 235, 0.07)" : "rgba(0, 0, 0, 0.015)");
            string maxPart = maxHeightPx > 0 ? $"max-height: {maxHeightPx}px; overflow-y: auto;" : string.Empty;
            return $"min-height: {minHeightPx}px; {maxPart} border: {border}; border-radius: 12px; background: {bg}; transition: background 0.15s, border-color 0.15s;";
        }

        private void MoveAllAvailableToShift(string targetShift)
        {
            if (string.IsNullOrWhiteSpace(targetShift)) return;
            foreach (var op in AllRotationItems.Where(x => string.IsNullOrEmpty(x.Turno)).ToList())
            {
                op.Turno = targetShift;
                op.Puesto = "Operador de almacen";
            }
            SyncSupervisorsForShifts();
            RefreshDropContainer();
        }

        private static bool IsSupervisorPuesto(string? puesto) =>
            !string.IsNullOrWhiteSpace(puesto) &&
            puesto.Contains("Supervisor", StringComparison.OrdinalIgnoreCase);

        // Computed properties to filter items dynamically based on their zone
        private List<ProgramacionTurnoDto> UnassignedOperators => AllRotationItems.Where(x => GetItemZone(x) == "disponible").ToList();
        
        private ProgramacionTurnoDto? Shift1Supervisor => AllRotationItems.FirstOrDefault(x => GetItemZone(x) == "supervisor_1");
        private ProgramacionTurnoDto? Shift2Supervisor => AllRotationItems.FirstOrDefault(x => GetItemZone(x) == "supervisor_2");
        private ProgramacionTurnoDto? Shift3Supervisor => AllRotationItems.FirstOrDefault(x => GetItemZone(x) == "supervisor_3");

        private int? Shift1SupervisorId => Shift1Supervisor?.EmpleadoId;
        private int? Shift2SupervisorId => Shift2Supervisor?.EmpleadoId;
        private int? Shift3SupervisorId => Shift3Supervisor?.EmpleadoId;

        private List<ProgramacionTurnoDto> Shift1Operators => AllRotationItems.Where(x => GetItemZone(x) == "turno_1").ToList();
        private List<ProgramacionTurnoDto> Shift2Operators => AllRotationItems.Where(x => GetItemZone(x) == "turno_2").ToList();
        private List<ProgramacionTurnoDto> Shift3Operators => AllRotationItems.Where(x => GetItemZone(x) == "turno_3").ToList();

        protected override async Task OnInitializedAsync()
        {
            SelectedMonday = GetMonday(DateTime.Today);
            var result = await Mediator.Send(new GetAllCombosQuery("Operaciones"));
            if (!result.Respuesta.ExisteError && result.Model != null)
            {
                OperacionesList = result.Model.ToList();
            }
        }

        private async Task OnOperacionChanged(int? opId)
        {
            SelectedOperacionId = opId;
            ShiftSchedules.Clear();
            EnsureShiftSchedulesInitialized();
            if (SelectedOperacionId.HasValue && SelectedMonday.HasValue)
            {
                await LoadWeekSchedule(SelectedMonday.Value);
            }
            else
            {
                ClearAllLists();
                RefreshDropContainer();
            }
        }

        private void ClearAllLists()
        {
            AllRotationItems = new List<ProgramacionTurnoDto>();
        }

        private void OnCantidadTurnosChanged()
        {
            // If the user changes quantity, we redistribute operators who are now in unsupported shifts
            foreach (var item in AllRotationItems)
            {
                string zone = GetItemZone(item);
                if (SelectedCantidadTurnos == 1 && (zone.EndsWith("_2") || zone.EndsWith("_3")))
                {
                    item.Turno = "";
                    item.Puesto = "Operador de almacen";
                    item.SupervisorId = null;
                }
                else if (SelectedCantidadTurnos == 2 && zone.EndsWith("_3"))
                {
                    item.Turno = "";
                    item.Puesto = "Operador de almacen";
                    item.SupervisorId = null;
                }
            }

            // Sync shift names on existing lists
            UpdateShiftNamesOnAssignedOperators();
            SyncSupervisorsForShifts();
            RefreshDropContainer();
        }

        private void UpdateShiftNamesOnAssignedOperators()
        {
            var names = GetShiftNames();
            foreach (var item in AllRotationItems)
            {
                if (string.IsNullOrEmpty(item.Turno)) continue;

                string zone = GetItemZone(item);
                if (zone.EndsWith("_1")) item.Turno = names[0];
                else if (zone.EndsWith("_2") && names.Count > 1) item.Turno = names[1];
                else if (zone.EndsWith("_3") && names.Count > 2) item.Turno = names[2];
            }
        }

        private List<string> GetShiftNames()
        {
            if (SelectedCantidadTurnos == 1) return new List<string> { "Turno Único" };
            if (SelectedCantidadTurnos == 3) return new List<string> { "Mañana", "Tarde", "Noche" };
            return new List<string> { "Diurno", "Nocturno" }; // Default 2 shifts
        }

        private DateTime GetMonday(DateTime date)
        {
            int diff = (7 + (date.DayOfWeek - DayOfWeek.Monday)) % 7;
            return date.AddDays(-1 * diff).Date;
        }

        private async Task LoadWeekSchedule(DateTime monday)
        {
            if (!SelectedOperacionId.HasValue) return;

            IsLoading = true;
            StateHasChanged();
            ClearAllLists();
            try
            {
                // Load turnos programming from DB
                var result = await Mediator.Send(new GetProgramacionTurnosQuery(monday, SelectedOperacionId.Value));
                if (!result.Respuesta.ExisteError)
                {
                    var savedList = result.Model?.ToList() ?? new List<ProgramacionTurnoDto>();

                    if (savedList.Any())
                    {
                        // Determine shift count based on saved names
                        bool hasThree = savedList.Any(x => x.Turno == "Mañana" || x.Turno == "Tarde" || x.Turno == "Noche");
                        bool hasOne = savedList.All(x => x.Turno == "Turno Único");
                        _selectedCantidadTurnos = hasThree ? 3 : (hasOne ? 1 : 2);

                        ShiftSchedules.Clear();
                        foreach (var grp in savedList.Where(x => !string.IsNullOrWhiteSpace(x.Turno)).GroupBy(x => x.Turno))
                        {
                            string ent = grp.Select(x => x.HoraEntrada).FirstOrDefault(h => !string.IsNullOrWhiteSpace(h)) ?? string.Empty;
                            string sal = grp.Select(x => x.HoraSalida).FirstOrDefault(h => !string.IsNullOrWhiteSpace(h)) ?? string.Empty;
                            if (!string.IsNullOrWhiteSpace(ent) && !string.IsNullOrWhiteSpace(sal))
                            {
                                ShiftSchedules[grp.Key] = (ent, sal);
                            }
                        }
                        EnsureShiftSchedulesInitialized();

                        // Populate all loaded items into the collection
                        AllRotationItems.AddRange(savedList);
                        SyncSchedulesForShifts();
                    }
                    else
                    {
                        ShiftSchedules.Clear();
                        EnsureShiftSchedulesInitialized();
                    }
                }
                else
                {
                    Snackbar.Add("Error al cargar turnos: " + result.Respuesta.MensajeError, Severity.Error);
                }
            }
            catch (Exception ex)
            {
                Snackbar.Add("Excepción al cargar turnos: " + ex.Message, Severity.Error);
            }
            finally
            {
                IsLoading = false;
                RefreshDropContainer();
            }
        }

        // Maps an item dynamically to its drop zone identifier
        private string GetItemZone(ProgramacionTurnoDto item)
        {
            if (string.IsNullOrEmpty(item.Turno))
            {
                return "disponible";
            }

            var names = GetShiftNames();
            bool isSupervisor = IsSupervisorPuesto(item.Puesto);

            if (item.Turno == names[0])
            {
                return isSupervisor ? "supervisor_1" : "turno_1";
            }
            if (names.Count > 1 && item.Turno == names[1])
            {
                return isSupervisor ? "supervisor_2" : "turno_2";
            }
            if (names.Count > 2 && item.Turno == names[2])
            {
                return isSupervisor ? "supervisor_3" : "turno_3";
            }

            return "disponible";
        }

        // Handles Drag & Drop assignment to a zone
        private void ApplyItemToZone(ProgramacionTurnoDto item, string targetZone)
        {
            if (item == null) return;

            var names = GetShiftNames();

            // Clear previous supervisor if a new one is dropped into the slot
            if (targetZone.StartsWith("supervisor_"))
            {
                // Find if there is already a supervisor assigned in that zone
                var currentSup = AllRotationItems.FirstOrDefault(x => GetItemZone(x) == targetZone);
                if (currentSup != null && currentSup != item)
                {
                    currentSup.Turno = "";
                    currentSup.Puesto = "Operador de almacen";
                    currentSup.SupervisorId = null;
                }

                item.Puesto = "Supervisor de personal";
            }
            else if (targetZone.StartsWith("turno_"))
            {
                item.Puesto = "Operador de almacen";
            }
            else if (targetZone == "disponible")
            {
                item.Puesto = "Operador de almacen";
            }

            // Assign new Turno value
            if (targetZone == "disponible")
            {
                item.Turno = "";
                item.SupervisorId = null;
            }
            else if (targetZone == "turno_1" || targetZone == "supervisor_1")
            {
                item.Turno = names[0];
            }
            else if (targetZone == "turno_2" || targetZone == "supervisor_2")
            {
                item.Turno = names[1];
            }
            else if (targetZone == "turno_3" || targetZone == "supervisor_3")
            {
                item.Turno = names[2];
            }

            SyncSupervisorsForShifts();
            RefreshDropContainer();
        }

        private void SyncSupervisorsForShifts()
        {
            var names = GetShiftNames();
            var shift1SupId = Shift1Supervisor?.EmpleadoId;
            var shift2SupId = Shift2Supervisor?.EmpleadoId;
            var shift3SupId = Shift3Supervisor?.EmpleadoId;

            foreach (var item in AllRotationItems)
            {
                if (!IsSupervisorPuesto(item.Puesto))
                {
                    if (item.Turno == names[0]) item.SupervisorId = shift1SupId;
                    else if (names.Count > 1 && item.Turno == names[1]) item.SupervisorId = shift2SupId;
                    else if (names.Count > 2 && item.Turno == names[2]) item.SupervisorId = shift3SupId;
                    else item.SupervisorId = null;
                }
            }
            SyncSchedulesForShifts();
        }

        private void MoveOperator(ProgramacionTurnoDto op, string targetShift)
        {
            var names = GetShiftNames();
            if (targetShift == "")
            {
                op.Turno = "";
                op.Puesto = "Operador de almacen";
                op.SupervisorId = null;
            }
            else if (targetShift == names[0])
            {
                op.Turno = names[0];
                op.Puesto = "Operador de almacen";
            }
            else if (SelectedCantidadTurnos > 1 && targetShift == names[1])
            {
                op.Turno = names[1];
                op.Puesto = "Operador de almacen";
            }
            else if (SelectedCantidadTurnos > 2 && targetShift == names[2])
            {
                op.Turno = names[2];
                op.Puesto = "Operador de almacen";
            }

            SyncSupervisorsForShifts();
            RefreshDropContainer();
        }

        private void AssignSupervisor(ProgramacionTurnoDto op, string targetShift)
        {
            var names = GetShiftNames();
            string targetZone = targetShift == names[0] ? "supervisor_1" :
                                (names.Count > 1 && targetShift == names[1] ? "supervisor_2" : "supervisor_3");

            // Reset current supervisor in that shift
            var currentSup = AllRotationItems.FirstOrDefault(x => GetItemZone(x) == targetZone);
            if (currentSup != null && currentSup != op)
            {
                currentSup.Turno = "";
                currentSup.Puesto = "Operador de almacen";
                currentSup.SupervisorId = null;
            }

            op.Turno = targetShift;
            op.Puesto = "Supervisor de personal";
            op.SupervisorId = null;

            SyncSupervisorsForShifts();
            RefreshDropContainer();
        }

        private void UnassignSupervisor(int index)
        {
            ProgramacionTurnoDto? sup = index == 0 ? Shift1Supervisor :
                                        (index == 1 ? Shift2Supervisor : Shift3Supervisor);

            if (sup != null)
            {
                sup.Turno = "";
                sup.Puesto = "Operador de almacen";
                sup.SupervisorId = null;
            }

            SyncSupervisorsForShifts();
            RefreshDropContainer();
        }

        private void RemoveOperatorCompletely(ProgramacionTurnoDto op)
        {
            AllRotationItems.Remove(op);
            SyncSupervisorsForShifts();
            RefreshDropContainer();
        }

        private void SwapSupervisors()
        {
            if (SelectedCantidadTurnos == 1)
            {
                Snackbar.Add("No hay suficientes turnos asignados para realizar un intercambio.", Severity.Warning);
                return;
            }

            var names = GetShiftNames();
            var s1 = Shift1Supervisor;
            var s2 = Shift2Supervisor;
            var s3 = Shift3Supervisor;

            if (SelectedCantidadTurnos == 2)
            {
                if (s1 != null) s1.Turno = names[1];
                if (s2 != null) s2.Turno = names[0];
            }
            else if (SelectedCantidadTurnos == 3)
            {
                if (s1 != null) s1.Turno = names[1];
                if (s2 != null) s2.Turno = names[2];
                if (s3 != null) s3.Turno = names[0];
            }

            SyncSupervisorsForShifts();
            Snackbar.Add("Supervisores rotados. Recuerde guardar la programación.", Severity.Info);
            RefreshDropContainer();
        }

        private async Task SaveChanges()
        {
            if (!SelectedMonday.HasValue || !SelectedOperacionId.HasValue) return;

            var pendingUnassigned = AllRotationItems
                .Where(x => string.IsNullOrEmpty(x.Turno))
                .ToList();

            if (pendingUnassigned.Count == AllRotationItems.Count && AllRotationItems.Any())
            {
                Snackbar.Add("Asigne al menos un colaborador de 'Personal Disponible' a un turno antes de guardar.", Severity.Warning);
                return;
            }

            IsLoading = true;
            StateHasChanged();
            try
            {
                var combined = new List<ProgramacionTurnoDto>();
                var names = GetShiftNames();
                DateTime fechaFin = SelectedMonday.Value.AddDays(6);

                // Collect all assigned items (both supervisors and operators)
                foreach (var item in AllRotationItems)
                {
                    if (!string.IsNullOrEmpty(item.Turno))
                    {
                        item.FechaInicio = SelectedMonday.Value;
                        item.FechaFin = fechaFin;
                        item.OperacionId = SelectedOperacionId.Value;
                        combined.Add(item);
                    }
                }

                // If combined is empty, we force a clear by sending a dummy item with EmpleadoId = 0
                if (!combined.Any())
                {
                    combined.Add(new ProgramacionTurnoDto
                    {
                        EmpleadoId = 0,
                        NombreCompleto = "CLEAR_ALL",
                        Puesto = "CLEAR_ALL",
                        Turno = "",
                        SupervisorId = null,
                        FechaInicio = SelectedMonday.Value,
                        FechaFin = fechaFin,
                        OperacionId = SelectedOperacionId.Value
                    });
                }

                var result = await Mediator.Send(new SaveProgramacionTurnosCommand(combined));
                if (!result.Respuesta.ExisteError)
                {
                    Snackbar.Add("Programación de turnos guardada exitosamente.", Severity.Success);
                    await LoadWeekSchedule(SelectedMonday.Value);

                    if (pendingUnassigned.Any())
                    {
                        var reloaded = AllRotationItems.ToList();
                        foreach (var u in pendingUnassigned)
                        {
                            if (!reloaded.Any(r => r.EmpleadoId == u.EmpleadoId))
                            {
                                reloaded.Add(u);
                            }
                        }
                        AllRotationItems = reloaded;
                        RefreshDropContainer();
                    }
                }
                else
                {
                    Snackbar.Add("Error al guardar: " + result.Respuesta.MensajeError, Severity.Error);
                }
            }
            catch (Exception ex)
            {
                Snackbar.Add("Excepción al guardar turnos: " + ex.Message, Severity.Error);
            }
            finally
            {
                IsLoading = false;
                RefreshDropContainer();
            }
        }

        private async Task AutoRotateNextWeek()
        {
            if (!SelectedMonday.HasValue || !SelectedOperacionId.HasValue) return;

            IsLoading = true;
            StateHasChanged();
            try
            {
                DateTime nextMonday = SelectedMonday.Value.AddDays(7);
                var result = await Mediator.Send(new AutoRotarTurnosCommand(SelectedMonday.Value, nextMonday, SelectedOperacionId.Value));
                if (!result.Respuesta.ExisteError)
                {
                    Snackbar.Add("Turnos rotados y copiados a la siguiente semana.", Severity.Success);
                    SelectedMonday = nextMonday;
                }
                else
                {
                    Snackbar.Add("Error al auto-rotar: " + result.Respuesta.MensajeError, Severity.Error);
                }
            }
            catch (Exception ex)
            {
                Snackbar.Add("Excepción al auto-rotar turnos: " + ex.Message, Severity.Error);
            }
            finally
            {
                IsLoading = false;
                StateHasChanged();
            }
        }

        private int GetColumnWidth()
        {
            if (SelectedCantidadTurnos == 1) return 6;
            if (SelectedCantidadTurnos == 2) return 4;
            return 3;
        }

        private string GetShiftHeaderStyle(int index)
        {
            if (index == 0) return "background: linear-gradient(135deg, #ffedd5 0%, #fef3c7 100%); padding: 12px; border-bottom: 1px solid #fed7aa;";
            if (index == 1) return "background: linear-gradient(135deg, #e0e7ff 0%, #e8f0fe 100%); padding: 12px; border-bottom: 1px solid #c7d2fe;";
            return "background: linear-gradient(135deg, #f1f5f9 0%, #e2e8f0 100%); padding: 12px; border-bottom: 1px solid #cbd5e1;";
        }

        private string GetShiftCardStyle(int index)
        {
            if (index == 0) return "border-radius: 16px; border: 1px solid #fed7aa; background: #fffcf8; overflow: hidden;";
            if (index == 1) return "border-radius: 16px; border: 1px solid #c7d2fe; background: #fafaff; overflow: hidden;";
            return "border-radius: 16px; border: 1px solid #cbd5e1; background: #f8fafc; overflow: hidden;";
        }

        private string GetShiftIcon(int index)
        {
            if (index == 0) return Icons.Material.Filled.WbSunny;
            if (index == 1) return Icons.Material.Filled.NightsStay;
            return Icons.Material.Filled.AccessTime;
        }

        private string GetShiftIconStyle(int index)
        {
            if (index == 0) return "color: #d97706; font-size: 2rem;";
            if (index == 1) return "color: #4f46e5; font-size: 2rem;";
            return "color: #475569; font-size: 2rem;";
        }

        private string GetShiftTitle(int index)
        {
            var names = GetShiftNames();
            if (index < names.Count) return names[index].ToUpper();
            return "TURNO";
        }

        private string GetShiftSubtitle(int index)
        {
            if (SelectedCantidadTurnos == 1) return "Jornada Única";
            if (SelectedCantidadTurnos == 2)
            {
                return index == 0 ? "Horario de Día" : "Horario de Noche";
            }
            if (index == 0) return "Turno Matutino";
            if (index == 1) return "Turno Vespertino";
            return "Turno Nocturno";
        }

        private string GetSupervisorCardBorderStyle(int index)
        {
            if (index == 0) return "background: #ffffff; border-radius: 12px; border: 1px dashed #f59e0b;";
            if (index == 1) return "background: #ffffff; border-radius: 12px; border: 1px dashed #6366f1;";
            return "background: #ffffff; border-radius: 12px; border: 1px dashed #64748b;";
        }

        private ProgramacionTurnoDto? GetShiftSupervisor(int index)
        {
            if (index == 0) return Shift1Supervisor;
            if (index == 1) return Shift2Supervisor;
            return Shift3Supervisor;
        }

        private List<ProgramacionTurnoDto> GetShiftOperators(int index)
        {
            if (index == 0) return Shift1Operators;
            if (index == 1) return Shift2Operators;
            return Shift3Operators;
        }

        private async Task OpenAddEmployeesDialog()
        {
            var parameters = new DialogParameters
            {
                ["PreferredDepartmentId"] = SelectedOperacionId,
                ["PreferredOperationName"] = OperacionesList.FirstOrDefault(x => x.id == SelectedOperacionId)?.nombre,
                ["ExistingEmployeeIds"] = AllRotationItems.Select(x => x.EmpleadoId).ToHashSet(),
                ["AvailableShifts"] = GetShiftNames()
            };
            var options = new DialogOptions { CloseOnEscapeKey = true, MaxWidth = MaxWidth.Medium, FullWidth = true };
            var dialog = await DialogService.ShowAsync<DialogAddEmployeesToRotation>("Buscar y Agregar Personal", parameters, options);
            var result = await dialog.Result;
            if (result != null && !result.Canceled)
            {
                List<OdooEmployeeDto>? selectedEmployees = null;
                string targetShift = string.Empty;

                if (result.Data is DialogAddEmployeesToRotation.AddEmployeesRotationResult addRes)
                {
                    selectedEmployees = addRes.Employees;
                    targetShift = addRes.TargetShift ?? string.Empty;
                }
                else if (result.Data is List<OdooEmployeeDto> legacyList)
                {
                    selectedEmployees = legacyList;
                }

                if (selectedEmployees == null || !selectedEmployees.Any())
                    return;

                var updatedList = AllRotationItems.ToList();
                int countAdded = 0;
                foreach (var emp in selectedEmployees)
                {
                    bool alreadyAssigned = updatedList.Any(o => o.EmpleadoId == emp.Id);

                    if (!alreadyAssigned)
                    {
                        bool esSup = IsSupervisorPuesto(emp.JobTitle);
                        string puestoAsignado = "Operador de almacen";
                        if (!string.IsNullOrEmpty(targetShift) && esSup)
                        {
                            // Si el turno aún no tiene supervisor, colocarlo como supervisor; si ya tiene, como operario
                            var names = GetShiftNames();
                            string supZone = targetShift == names[0] ? "supervisor_1" : (names.Count > 1 && targetShift == names[1] ? "supervisor_2" : "supervisor_3");
                            if (!updatedList.Any(x => GetItemZone(x) == supZone))
                            {
                                puestoAsignado = "Supervisor de personal";
                            }
                        }
                        else if (string.IsNullOrEmpty(targetShift) && esSup)
                        {
                            puestoAsignado = "Supervisor de personal";
                        }

                        updatedList.Add(new ProgramacionTurnoDto
                        {
                            EmpleadoId = emp.Id,
                            NombreCompleto = emp.Name ?? $"Colaborador #{emp.Id}",
                            Puesto = puestoAsignado,
                            Turno = targetShift,
                            SupervisorId = null
                        });
                        countAdded++;
                    }
                }

                if (countAdded > 0)
                {
                    AllRotationItems = updatedList;
                    SyncSupervisorsForShifts();
                    string destTxt = string.IsNullOrEmpty(targetShift) ? "Personal Disponible" : $"Turno {targetShift}";
                    Snackbar.Add($"Se agregaron {countAdded} colaborador(es) a {destTxt}.", Severity.Success);
                    RefreshDropContainer();
                }
                else
                {
                    Snackbar.Add("Los empleados seleccionados ya estaban incluidos en la programación.", Severity.Info);
                }
            }
        }
    }
}
