using System;
using MediatR;
using Modelo.Entidades.Nomina;
using Modelo.Interfaces;

namespace BsOperaciones.Application.Features.Odoo.Queries
{
    public class GetAguinaldoPreviewQuery : IRequest<IListResponse<AguinaldoPreviewItem>>
    {
        public DateTime FechaCorte { get; set; }
        public int OperacionId { get; set; }

        public GetAguinaldoPreviewQuery(DateTime fechaCorte, int operacionId = 0)
        {
            FechaCorte = fechaCorte;
            OperacionId = operacionId;
        }
    }
}
