using System.Threading;
using System.Threading.Tasks;
using BsOperaciones.Application.Features.Odoo.Command;
using HostService.Interfaces;
using MediatR;
using Modelo.Interfaces;

namespace BsOperaciones.Application.Features.Odoo.Handlers.Write
{
    public class CreateAguinaldoPayrollHandler : IRequestHandler<CreateAguinaldoPayrollCommand, IResponse>
    {
        private readonly IOdooService _odoo;
        public CreateAguinaldoPayrollHandler(IOdooService odoo) { _odoo = odoo; }

        public async Task<IResponse> Handle(CreateAguinaldoPayrollCommand request, CancellationToken cancellationToken)
        {
            return await _odoo.CreateAguinaldoPayroll(request.Inicio, request.Fin, request.Nombre, request.AgruparPorCliente, request.Model);
        }
    }
}
