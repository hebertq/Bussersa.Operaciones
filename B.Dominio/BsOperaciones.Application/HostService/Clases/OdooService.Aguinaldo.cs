using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using HostService.Interfaces;
using Modelo.ClasesGenericas;
using Modelo.Entidades.Nomina;
using Modelo.Interfaces;

namespace HostService.Clases
{
    public partial class OdooService : IOdooService
    {
        public async Task<IListResponse<AguinaldoPreviewItem>> GetAguinaldoPreview(DateTime fechaCorte, int operacionId = 0)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod()?.Name}";
            var response = new ListResponse<AguinaldoPreviewItem>();
            try
            {
                string queryStr = $"fechaCorte={fechaCorte:yyyy-MM-dd}&operacionId={operacionId}";
                var requestUrl = CreateRequestUri("OdQuery/GetAguinaldoPreview", queryStr);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<AguinaldoPreviewItem>(reg.detail?.ToString() ?? "[]");
                    else
                        response.Respuesta.SetError(reg.errors?.ToString() ?? "Error al consultar aguinaldo.", ErrorType.Servicio, "");
                }
                else
                {
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
                }
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> CreateAguinaldoPayroll(DateTime inicio, DateTime fin, string nombre, bool agruparPorCliente, List<AguinaldoPreviewItem> items)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod()?.Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var model = new CreateAguinaldoPayrollRequest
                {
                    Inicio = inicio,
                    Fin = fin,
                    Nombre = nombre,
                    AgruparPorCliente = agruparPorCliente,
                    Param = items ?? new List<AguinaldoPreviewItem>()
                };

                var requestUrl = CreateRequestUri("OCommand/CreateAguinaldoPayroll");
                var registro = await PostAsync(requestUrl, model);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors?.ToString() ?? "Error al crear nómina de aguinaldo.", ErrorType.Servicio, "");
                }
                else
                {
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
                }
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }
    }
}
