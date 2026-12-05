using System.Threading;
using System.Threading.Tasks;
using BsOperaciones.Application.Features.Odoo.Queries;
using HostService.Interfaces;
using MediatR;
using Modelo.Entidades.Nomina;
using Modelo.Interfaces;

namespace BsOperaciones.Application.Features.Odoo.Handlers.Read
{
    public class GetAguinaldoPreviewHandler : IRequestHandler<GetAguinaldoPreviewQuery, IListResponse<AguinaldoPreviewItem>>
    {
        private readonly IOdooService _odoo;
        public GetAguinaldoPreviewHandler(IOdooService odoo) { _odoo = odoo; }

        public async Task<IListResponse<AguinaldoPreviewItem>> Handle(GetAguinaldoPreviewQuery request, CancellationToken cancellationToken)
        {
            return await _odoo.GetAguinaldoPreview(request.FechaCorte, request.OperacionId);
        }
    }
}
