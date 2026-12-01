using System.Collections.Generic;
using MediatR;
using Modelo.Entidades.Nomina;
using Modelo.Interfaces;

namespace BsOperaciones.Application.Features.Odoo.Command
{
    public record UpdatePagoLiquidacionCommand(List<PagoLiquidacionUpdateDto> Items) : IRequest<IResponse>;
}
