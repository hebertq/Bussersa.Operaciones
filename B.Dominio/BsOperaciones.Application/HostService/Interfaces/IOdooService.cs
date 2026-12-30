using Modelo.ClasesGenericas;
using Modelo.Entidades.Entradas.Odoo;
using Modelo.Entidades.Nomina;
using Modelo.Interfaces;
using Modelo.Report;
using Modelo.Admin;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HostService.Interfaces
{
    public partial interface IOdooService
    {
        Task<IListResponse<PayrollMonthRecord>> GetAllNominaMensualCierre(int AnioMes);
        Task<IListResponse<SettlementReportRecord>> GetReporteLiquidaciones(int anio, int mes, int clienteId);
        Task<IListResponse<Combos>> GetAllCombosHost(string combo);
        Task<IListResponse<DiaFeriado>> GetAllDiasFeriados();
        Task<IResponse> Crudferiado(DiaFeriado model, int op);
        Task<IResponse> AddAllMarcadas(List<HoraEntrada> model, int operacion, string opname, string fecha);
        Task<ISingleResponse<DiasTrabajados>> AddMarcadasId(DiasTrabajados param, int operacion);
        Task<ISingleResponse<DiasTrabajados>> GetMarcadaId(int idmarcada);
        Task<IResponse> CerrarNominaActivas(int model);
        Task<IResponse> CrearNomina(SolicitarNomina model);
        Task<IResponse> CrearNominaMasiva(List<SolicitarNomina> model);
        Task<IListResponse<DiasTrabajados>> GetAllDiasTrabajados(typeeinout rango);
        Task<IListResponse<DiasxempleadosOpera>> GetAllDiasTrabajadosOperacion(typeeinout rango);
        Task<IListResponse<DiasTrabajadosAreas>> GetAllMarcadasFacturar(typeeinout rango);
        Task<IListResponse<diasxpagarperiodo>> GetAllDiasxPagar(typeeinout rango);
        Task<IListResponse<nominatype>> GetAllPagoNomina(int idnomina);
        Task<IListResponse<EmpleadosActivos>> GetAllEmpleadosActivos();
        Task<IResponse> ActualizarEmpleadosInss(List<EmpleadosActivos> model);
        Task<IListResponse<NominaMensualReportar>> AddCerrarMesNomina(int Anio,int Mes);
        Task<IListResponse<NominaMensualReportar>> GetNominaMensualInss(int Anio, int Mes);
        Task<IResponse> AddCierreMarcadaFacturar(List<DiasTrabajadosAreas> model, int operacion);
        Task<IListResponse<ReporteCierreMarcadas>> GetCierreFacturaRango(int Operacion, DateTime Inicio, DateTime Fin);
        Task<IListResponse<ReporteCierreMarcadas>> GetCierreFacturaMes(int Anio, int Mes, int Operacion);
        Task<IListResponse<ReporteCierreMarcadas>> GetCierreGlobal(int Anio, int Mes);
        Task<IListResponse<SeveranceDetail>> GetAllPendingSeverance();
        Task<IResponse> CreateSettlementPayroll(DateTime Inicio, DateTime Fin, string Nombre, List<SeveranceDetail> Param);
        Task<IResponse> ActualizarMetodoPagoLiquidacion(List<PagoLiquidacionUpdateDto> items);
        Task<ISingleResponse<FileNameString>> PrintPayrollPdf(string nombre, repnominapago modelo);
        Task<ISingleResponse<FileNameString>> PrintCotizacionPdf(List<Guid> ids, List<string>? selectedSkus = null);
        Task<ISingleResponse<FileNameString>> PrintCotizacionDesglosePdf(List<Guid> ids, List<string>? selectedSkus = null);
        Task<ISingleResponse<FileNameString>> PrintDescriptorPdf(int id);
        Task<ISingleResponse<FileNameString>> PrintMatrizDescriptoresPdf(object matrixData);
        Task<ISingleResponse<FileNameString>> GenerateExcel(MultiSheetExcelRequest request);
        Task<IListResponse<Modelo.Entidades.Operaciones.ProgramacionTurnoDto>> GetProgramacionTurnos(DateTime fechaInicio, int operacionId);
        Task<IListResponse<OdooEmployeeDto>> GetEmployeesForRotation(int operacionId);
        Task<IListResponse<OdooEmployeeDto>> GetAllActiveEmployeesForRotation();
        Task<IResponse> SaveProgramacionTurnos(List<Modelo.Entidades.Operaciones.ProgramacionTurnoDto> turnos);
        Task<IResponse> AutoRotarTurnos(DateTime fechaInicioActual, DateTime fechaInicioSiguiente, int operacionId);
        Task<IListResponse<User>> GetUsers();
        Task<IResponse> AddUser(User user);
        Task<IResponse> UpdateUser(User user);
        Task<IResponse> DeleteUser(int id);
        Task<IListResponse<AdmonGroup>> GetGroups();
        Task<IResponse> AddGroup(AdmonGroup group);
        Task<IResponse> UpdateGroup(AdmonGroup group);
        Task<IResponse> DeleteGroup(int id);
        Task<IListResponse<AdmonRole>> GetGroupRoles(int groupId);
        Task<IResponse> SaveGroupRoles(Modelo.Admin.GroupRolesRequest request);
        Task<IListResponse<AdmonRole>> GetRoles();
        Task<IResponse> AddRole(AdmonRole role);
        Task<IResponse> UpdateRole(AdmonRole role);
        Task<IResponse> DeleteRole(int id);
        Task<IListResponse<AdmonMenu>> GetRoleMenus(int roleId);
        Task<IResponse> SaveRoleMenus(Modelo.Admin.RoleMenusRequest request);
        Task<IListResponse<AdmonMenu>> GetMenus();
        Task<IResponse> AddMenu(AdmonMenu menu);
        Task<IResponse> UpdateMenu(AdmonMenu menu);
        Task<IResponse> DeleteMenu(int id);

        // --- MÓDULO COMERCIAL Y COTIZADOR ---
        Task<IListResponse<Modelo.Comercial.CatalogoResponse>> GetCatalogosComercial();
        Task<IResponse> SaveCotizacion(Modelo.Comercial.Cotizacion cotizacion);
        Task<IListResponse<Modelo.Comercial.Cotizacion>> GetCotizaciones();
        Task<IResponse> DeleteCotizacion(Guid id);
        Task<IResponse> SaveCatalogoEpp(Modelo.Comercial.CatalogoEpp epp);
        Task<IResponse> DeleteCatalogoEpp(int id);
        Task<IResponse> SaveCatalogoViatico(Modelo.Comercial.CatalogoViatico viatico);
        Task<IResponse> DeleteCatalogoViatico(int id);
        Task<IResponse> SaveCatalogoMaquinaria(Modelo.Comercial.CatalogoMaquinaria machinery);
        Task<IResponse> DeleteCatalogoMaquinaria(int id);
        Task<IResponse> SaveCatalogoMaterial(Modelo.Comercial.CatalogoMaterial material);
        Task<IResponse> DeleteCatalogoMaterial(int id);
        Task<IResponse> SaveCargosSocialesConfig(Modelo.Comercial.CargosSocialesConfig config);

        // --- DASHBOARD DE RENTABILIDAD ---
        Task<IListResponse<Modelo.Comercial.DashboardResponse>> GetDashboardData(string mes, string turno);
        Task<IListResponse<string>> GetDashboardMonths();
        Task<IResponse> UploadDashboardExcel(byte[] fileBytes, string fileName, string mes);
        Task<SingleResponse<List<string>>> ParseProductsExcel(byte[] fileBytes, string fileName);

        // --- DESCRIPTORES DE PUESTO ---
        Task<IListResponse<Modelo.Comercial.JobDescription>> GetJobDescriptions();
        Task<IResponse> SaveJobDescription(Modelo.Comercial.JobDescription job);
        Task<IResponse> DeleteJobDescription(int id);

        // --- MATRIZ RACI ---
        Task<IListResponse<Modelo.Comercial.JobMatrix>> GetJobMatrices();
        Task<IResponse> SaveJobMatrix(Modelo.Comercial.JobMatrix matrix);
        Task<IResponse> DeleteJobMatrix(int id);
        Task<IListResponse<Modelo.Comercial.JobFunction>> GetJobFunctions();
        Task<IResponse> SaveJobFunction(Modelo.Comercial.JobFunction function);
        Task<IResponse> DeleteJobFunction(int id);
        Task<IListResponse<Modelo.Comercial.RaciAssignment>> GetRaciAssignments();
        Task<IResponse> SaveRaciAssignments(List<Modelo.Comercial.RaciAssignment> assignments);
        Task<IResponse> ImportarVariantes(List<ImportarVarianteItem> model);
        Task<IListResponse<Combos>> GetProductTemplates();
        Task<IListResponse<OdooVariantDto>> GetProductVariants(int templateId);
        Task<IListResponse<OdooVariantDto>> GetAllProductVariants();


        Task<IResponse> ActualizarPreciosVariantes(List<OdooVariantDto> model);

        // --- PRODUCCIÓN DIARIA ---
        Task<IResponse> ImportarProduccionDiaria(List<ProduccionDiariaDto> items);
        Task<IListResponse<ProduccionDiariaDto>> GetProduccionDiaria(DateTime? inicio, DateTime? fin, int? operacionId, string? estadoFactura, string? tipoPlantilla = null);
        Task<IResponse> UpdateProduccionDiaria(ProduccionDiariaDto item);
        Task<IResponse> ConsolidarProforma(ConsolidarProformaRequest request);
        Task<IResponse> ActualizarOrdenItemProforma(int itemId, int orden);
        Task<ISingleResponse<FileResponseDto>> GenerarFormatoExcel(GenerarFormatoRequest request);
        Task<IResponse> DeleteProduccionDiaria(int id);
        Task<IResponse> DeleteBulkProduccionDiaria(List<int> ids);
        Task<IResponse> GenerarProformasOdoo(GenerarProformasOdooRequest request);
        Task<IListResponse<JornadaConfiguracion>> GetAllJornadaConfiguraciones();
        Task<IListResponse<Combos>> GetAllEstructurasSalariales();
        Task<IResponse> SaveJornadaConfiguracion(JornadaConfiguracion model);
        Task<IResponse> DeleteJornadaConfiguracion(int id);
        Task<IListResponse<ReglaJornada>> GetAllReglasJornadas();
        Task<IResponse> SaveReglaJornada(ReglaJornada model);
        Task<IResponse> DeleteReglaJornada(int id);
        Task<IListResponse<AsignacionJornadaCliente>> GetAllAsignacionesJornada();
        Task<IResponse> SaveAsignacionJornada(AsignacionJornadaCliente model);
        Task<IResponse> DeleteAsignacionJornada(int id);
        Task<IListResponse<ReglaAtomica>> GetAllReglasAtomicas();
        Task<IResponse> SaveReglaAtomica(ReglaAtomica model);
        Task<IResponse> DeleteReglaAtomica(string codigoRegla);

        // --- PRODUCTOS ADICIONALES CONFIG ---
        Task<IListResponse<Modelo.Entidades.Operaciones.ProductoAdicionalConfig>> GetAllProductosAdicionalesConfig();
        Task<IResponse> SaveProductoAdicionalConfig(Modelo.Entidades.Operaciones.ProductoAdicionalConfig model);
        Task<IResponse> DeleteProductoAdicionalConfig(int id);
        Task<IListResponse<CostoNominaMensualClienteDto>> GetCostoNominaMensualCliente(int periodo);

        // --- ASOCIACIÓN DE OPERACIONES ---
        Task<IListResponse<Modelo.Entidades.Operaciones.AsociacionOperacionDto>> GetAllAsociacionesOperacion();
        Task<IResponse> SaveAsociacionOperacion(Modelo.Entidades.Operaciones.AsociacionOperacionDto model);
        Task<IResponse> DeleteAsociacionOperacion(int id);

        // --- RENTABILIDAD CON PRECISIÓN Y PRÉSTAMOS DE PERSONAL ---
        Task<ISingleResponse<Modelo.Comercial.RentabilidadPrecisionConsolidadoDto>> GetRentabilidadPrecision(int periodo, int? operacionId = null, decimal margenObjetivo = 0.20m);
        Task<IListResponse<Modelo.Comercial.RentabilidadCargoConsolidadoDto>> GetRentabilidadCargos(int periodo, int? operacionId = null, decimal margenObjetivo = 0.20m);
        Task<IListResponse<Modelo.Comercial.AuditoriaIncidenciasOperacionDto>> GetAuditoriaIncidencias(DateTime inicio, DateTime fin, int? operacionId = null);

        // --- REGLAS DE COBRO POR CLIENTE ---
        Task<IListResponse<Modelo.Entidades.Operaciones.ReglaCobroClienteDto>> GetReglasCobroCliente(int operacionId);
        Task<IResponse> SaveReglasCobroCliente(int operacionId, List<Modelo.Entidades.Operaciones.ReglaCobroClienteDto> reglas);
        Task<IResponse> DeleteReglaCobroCliente(int id);

        // --- CATÁLOGO DE CARGOS ODOO (hr_job) ---
        Task<IListResponse<Combos>> GetHrJobs();

        // --- MOVIMIENTOS DE PERSONAL A REDMINE ---
        Task<ISingleResponse<Modelo.ClasesGenericas.ResultadoCreacionMovimientosDto>> CrearMovimientosPersonalMasivo(Modelo.ClasesGenericas.CrearMovimientosPersonalRequestDto request);

        // --- GASTOS OPERATIVOS REDMINE ---
        Task<IListResponse<Modelo.ClasesGenericas.GastoOperativoDto>> GetGastosOperativosMensuales(int? anio = null, int? mes = null, int? periodo = null, int? operacionId = null);
        Task<ISingleResponse<Modelo.ClasesGenericas.SincronizarGastosOperativosResponseDto>> SincronizarGastosOperativosRedmine(int? anio = null, int? mes = null);

        // --- CATÁLOGO DE TARIFAS Y COSTOS POR CLIENTE Y PUESTO ---
        Task<IListResponse<Modelo.Comercial.TarifaClientePuestoDto>> GetTarifasClientePuesto(int? operacionId = null);
        Task<IResponse> SaveTarifaClientePuesto(Modelo.Comercial.TarifaClientePuestoDto dto);
        Task<IResponse> DeleteTarifaClientePuesto(int id);

        // --- ASIGNACIÓN DE ASISTENCIA A PRODUCCIÓN Y CATÁLOGO DE VARIANTES ---
        Task<IListResponse<Modelo.Entidades.Operaciones.CatalogoServicioPuestoAreaDto>> GetCatalogoServicioPuestoArea(int operacionId);
        Task<IResponse> SaveCatalogoServicioPuestoArea(Modelo.Entidades.Operaciones.CatalogoServicioPuestoAreaDto dto);
        Task<IResponse> DeleteCatalogoServicioPuestoArea(int id);
        Task<IListResponse<Modelo.Entidades.Operaciones.MarcadaAsistenciaProduccionDto>> GetMarcadasSemanalesAsignacion(int operacionId, DateTime inicio, DateTime fin, bool soloPendientes = false, bool excluirSupervisores = true, string? supervisoresExcluidos = null, bool aplicarReglas = true);
        Task<IListResponse<Modelo.Entidades.Operaciones.GrillaProduccionSemanalDto>> GetGrillaProduccionSemanal(int operacionId, DateTime inicio, DateTime fin, bool soloPendientes = false, bool excluirSupervisores = true, string? supervisoresExcluidos = null, bool aplicarReglas = true);
        Task<IResponse> AsignarMarcadasProduccion(Modelo.Entidades.Operaciones.AsignarMarcadasProduccionRequest request);
        Task<IResponse> DesasignarMarcadasProduccion(string numeroAsignacion);
        Task<IListResponse<Modelo.Entidades.Operaciones.HistoricoAsignacionProduccionDto>> GetHistoricoAsignacionesProduccion(int operacionId, int anio);
        Task<IResponse> SellarLoteActividades(Modelo.Entidades.Operaciones.SellarLoteActividadesRequest request);
        Task<IResponse> DesellarLoteActividades(string numeroLote);
        Task<IListResponse<Modelo.Entidades.Operaciones.HistoricoLoteActividadesDto>> GetHistoricoLotesActividades(int operacionId, int anio);
        Task<IListResponse<string>> GetAreasOperacion(int operacionId);
        Task<IListResponse<Modelo.ClasesGenericas.Combos>> GetOdooAreasAtributo();
        Task<IListResponse<Modelo.ClasesGenericas.ClienteAreaDto>> GetAllClienteAreas();
        Task<IResponse> GuardarClienteArea(Modelo.ClasesGenericas.GuardarClienteAreaRequest request);
        Task<IResponse> EliminarClienteArea(int id);
        Task<ISingleResponse<Modelo.Entidades.Operaciones.CatalogoActividadesTabletDto>> GetCatalogoActividadesTablet(string? supervisorUsuario = null);
        Task<IListResponse<Modelo.Entidades.Operaciones.ClienteActividadConfigDto>> GetClienteActividadesConfig(int operacionId, string? areaNombre = null, string? supervisorUsuario = null);
        Task<IResponse> GuardarClienteActividadConfig(Modelo.Entidades.Operaciones.ClienteActividadConfigDto dto);
        Task<IResponse> EliminarClienteActividadConfig(int id);

        // --- MOVIMIENTOS DE PERSONAL DIARIO (TABLET) ---
        Task<IListResponse<Modelo.ClasesGenericas.MovimientoPersonalDiarioDto>> GetMovimientosPersonalDiario(DateTime fecha, int operacionId = 0, string usuario = "");
        Task<IListResponse<Modelo.ClasesGenericas.MovimientoPersonalDiarioDto>> GetTurnosOcupadosFecha(DateTime fecha);
        Task<IListResponse<Modelo.ClasesGenericas.MovimientoPersonalDiarioDto>> ConsultarMovimientosAuditoria(DateTime fechaDesde, DateTime fechaHasta, string? cliente = null, string? area = null, string? usuario = null, string? condicion = null, string? busqueda = null);
        Task<IResponse> SaveMovimientosPersonalDiario(Modelo.ClasesGenericas.GuardarMovimientosPersonalDiarioRequest request);
        Task<IResponse> DeleteMovimientoPersonalDiario(int id);
        Task<IResponse> ClonarMovimientosDiaAnterior(Modelo.ClasesGenericas.ClonarMovimientosDiaAnteriorRequest request);
        Task<IResponse> UpdateSyncHelpdeskMovimientos(Modelo.ClasesGenericas.ActualizarSyncHelpdeskRequest request);

        // --- PLANTILLA DE PERSONAL DEL SUPERVISOR ---
        Task<IListResponse<Modelo.ClasesGenericas.SupervisorPlantillaItemDto>> GetSupervisorPlantilla(string usuario = "");
        Task<IResponse> SaveSupervisorPlantillaItem(Modelo.ClasesGenericas.SupervisorPlantillaItemDto item);
        Task<IResponse> SaveSupervisorPlantillaMasivo(Modelo.ClasesGenericas.GuardarSupervisorPlantillaRequest request);
        Task<IResponse> DeleteSupervisorPlantillaItem(int id, string usuario = "");

        // --- PERSONAL POR CLIENTE (ADMINISTRACION DE SUPERVISION) ---
        Task<IListResponse<Modelo.ClasesGenericas.PersonalClienteItemDto>> GetPersonalCliente(string cliente = "", string usuario = "");
        Task<IResponse> SavePersonalClienteItem(Modelo.ClasesGenericas.PersonalClienteItemDto item);
        Task<IResponse> SavePersonalClienteMasivo(Modelo.ClasesGenericas.GuardarPersonalClienteRequest request);
        Task<IResponse> DeletePersonalClienteItem(int id);
        Task<IListResponse<Modelo.ClasesGenericas.PersonalClienteItemDto>> PrecargarPersonalClienteDesdeOperacion(Modelo.ClasesGenericas.PrecargarPersonalClienteRequest request);
        // --- ASIGNACION DE CLIENTES POR SUPERVISOR ---
        Task<IListResponse<Modelo.ClasesGenericas.SupervisorClienteDto>> GetSupervisorClientes(string usuario = "", string cliente = "");
        Task<IResponse> SaveSupervisorCliente(Modelo.ClasesGenericas.GuardarSupervisorClienteRequest request);
        Task<IResponse> DeleteSupervisorCliente(int id);
        Task<IResponse> UpdateSupervisorClienteModulos(int id, bool aplicaHoras, bool aplicaActividades, bool? aplicaHorasExtras = null);

        // --- AUTORIZACIÓN DE HORAS EXTRAS CON FIRMA DIGITAL, HELPDESK Y RECIBOS ---
        Task<IListResponse<Modelo.ClasesGenericas.ClienteConfigHorasExtrasDto>> GetConfigClientesHorasExtras();
        Task<IResponse> SaveConfigClienteHorasExtras(Modelo.ClasesGenericas.ClienteConfigHorasExtrasDto request);
        Task<ISingleResponse<Modelo.ClasesGenericas.ResultadoCreacionAutorizacionHeDto>> CrearAutorizacionHorasExtras(Modelo.ClasesGenericas.CrearAutorizacionHorasExtrasRequestDto request);
        Task<ISingleResponse<Modelo.ClasesGenericas.AutorizacionHorasExtrasDto>> AgregarFirmaAutorizacionHorasExtras(Modelo.ClasesGenericas.AgregarFirmaAutorizacionRequestDto request);
        Task<IListResponse<Modelo.ClasesGenericas.AutorizacionHorasExtrasDto>> GetAutorizacionesHorasExtras(DateTime? fechaDesde = null, DateTime? fechaHasta = null, int? operacionId = null, string? cliente = null, int? codigoEmpleado = null, string? estado = null, bool incluirFirmas = true);
        Task<ISingleResponse<Modelo.ClasesGenericas.AutorizacionHorasExtrasDto>> GetReciboAutorizacionPorToken(string token);
        Task<ISingleResponse<Modelo.ClasesGenericas.AutorizacionHorasExtrasDto>> GetReciboAutorizacionPorId(int id);
        Task<IResponse> AnularAutorizacionHorasExtras(int id);
        Task<ISingleResponse<Modelo.ClasesGenericas.SincronizarAutorizacionesHeResultDto>> SincronizarAutorizacionesRedmine(DateTime? fechaDesde = null, DateTime? fechaHasta = null, int? operacionId = null);

        // --- PLANTILLA DE REQUERIMIENTOS / TURNOS DEL CLIENTE (PRECARGA EXCEL / SHEETS) ---
        Task<IListResponse<Modelo.ClasesGenericas.PlantillaClienteTurnoDto>> GetPlantillaClienteTurnos(string cliente = "");
        Task<IResponse> SavePlantillaClienteTurno(Modelo.ClasesGenericas.GuardarPlantillaClienteTurnoRequest request);
        Task<IResponse> SavePlantillaClienteTurnosBloque(Modelo.ClasesGenericas.GuardarPlantillaClienteTurnosBloqueRequest request);
        Task<IResponse> DeletePlantillaClienteTurno(int id);

        // --- AUSENCIAS DE PERSONAL (HELPDESK TRACKER 8 & ODOO LEAVE TYPES) ---
        Task<IListResponse<Combos>> GetTiposAusencias();
        Task<ISingleResponse<Modelo.ClasesGenericas.ResultadoCreacionAusenciasDto>> CrearAusenciasPersonalMasivo(Modelo.ClasesGenericas.CrearAusenciasPersonalRequestDto request);
        Task<ISingleResponse<Modelo.ClasesGenericas.ResultadoCreacionBonosDto>> CrearBonosPersonalMasivo(Modelo.ClasesGenericas.CrearBonosPersonalRequestDto request);

        // --- REGLAS DE VIATICOS POR CLIENTE Y AREA (SUPERVISION / ADMINISTRACION) ---
        Task<IListResponse<Modelo.ClasesGenericas.ReglaViaticoDto>> GetAllReglasViaticos(string cliente = "", string area = "");
        Task<IResponse> GuardarReglaViatico(Modelo.ClasesGenericas.ReglaViaticoDto request);
        Task<IResponse> EliminarReglaViatico(int id);

        // --- GESTIÓN DE EPP Y UNIFORMES ---
        Task<IListResponse<Modelo.Entidades.Operaciones.EppCatalogoItemDto>> GetCatalogoEpp();
        Task<IListResponse<Modelo.Entidades.Operaciones.EppEntregaDto>> GetHistorialEntregasEpp(int? empleadoId = null, DateTime? fechaInicio = null, DateTime? fechaFin = null);
        Task<IResponse> RegistrarEntregaEpp(Modelo.Entidades.Operaciones.EppEntregaDto entrega);

        // --- PERFIL DE USUARIO Y BAJA UNIFICADA (OPERACIONES + ADMIN + HELPDESK) ---
        Task<ISingleResponse<UserProfileDto>> GetMyProfile();
        Task<IResponse> UpdateMyProfile(UpdateMyProfileRequest request);
        Task<IResponse> ChangeMyPassword(ChangeMyPasswordRequest request);
        Task<ISingleResponse<UserLinkCatalogsDto>> GetUserLinkCatalogs();
        Task<ISingleResponse<ToggleUserStatusResultDto>> ToggleUserStatus(ToggleUserStatusRequest request);
    }
}

