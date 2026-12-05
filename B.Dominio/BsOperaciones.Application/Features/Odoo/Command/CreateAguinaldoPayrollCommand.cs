using System;
using System.Collections.Generic;
using MediatR;
using Modelo.Entidades.Nomina;
using Modelo.Interfaces;

namespace BsOperaciones.Application.Features.Odoo.Command
{
    public class CreateAguinaldoPayrollCommand : IRequest<IResponse>
    {
        public DateTime Inicio { get; set; }
        public DateTime Fin { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public bool AgruparPorCliente { get; set; } = true;
        public List<AguinaldoPreviewItem> Model { get; set; } = new();
    }
}
