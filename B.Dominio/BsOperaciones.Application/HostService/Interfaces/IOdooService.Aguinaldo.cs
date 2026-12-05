using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Modelo.Entidades.Nomina;
using Modelo.Interfaces;

namespace HostService.Interfaces
{
    public partial interface IOdooService
    {
        Task<IListResponse<AguinaldoPreviewItem>> GetAguinaldoPreview(DateTime fechaCorte, int operacionId = 0);
        Task<IResponse> CreateAguinaldoPayroll(DateTime inicio, DateTime fin, string nombre, bool agruparPorCliente, List<AguinaldoPreviewItem> items);
    }
}
