using BsOperaciones.Application.Features.Odoo.Command;
using HostService.Interfaces;
using MediatR;
using Modelo.Interfaces;

namespace BsOperaciones.Application.Features.Odoo.Handlers.Write
{
    public class UpdatePagoLiquidacionHandler : IRequestHandler<UpdatePagoLiquidacionCommand, IResponse>
    {
        private readonly IOdooService _Odo;
        public UpdatePagoLiquidacionHandler(IOdooService adm) { _Odo = adm; }

        public async Task<IResponse> Handle(UpdatePagoLiquidacionCommand request, CancellationToken cancellationToken)
        {
            return await _Odo.ActualizarMetodoPagoLiquidacion(request.Items);
        }
    }
}
