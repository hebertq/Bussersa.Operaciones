using System;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using Modelo.Entidades.Nomina;

namespace BsOperaciones.Pages.Nomina.CrearNomina.Liquidaciones
{
    public partial class DialogEditarLiquidacion : ComponentBase
    {
        [CascadingParameter] protected IMudDialogInstance MudDialog { get; set; }
        [Parameter] public SeveranceDetail Item { get; set; }

        protected bool EsCheque => string.Equals(Item?.tipo_pago, "CHEQUE", StringComparison.OrdinalIgnoreCase);
        protected bool EsTransferencia => string.Equals(Item?.tipo_pago, "TRANSFERENCIA", StringComparison.OrdinalIgnoreCase);
        protected bool UsaReferencia => EsCheque || EsTransferencia;

        private static string NormalizarTipoPago(string? valor)
        {
            var v = valor?.Trim().ToUpperInvariant();
            return (v == "CHEQUE" || v == "TRANSFERENCIA") ? v : "EFECTIVO";
        }

        protected void OnChangeTipoPago(string nuevoTipo)
        {
            Item.tipo_pago = NormalizarTipoPago(nuevoTipo);
            if (!UsaReferencia)
                Item.numero_cheque = string.Empty;
        }

        protected void Submit()
        {
            Item.tipo_pago = NormalizarTipoPago(Item.tipo_pago);
            Item.numero_cheque = UsaReferencia ? (Item.numero_cheque?.Trim() ?? string.Empty) : string.Empty;
            MudDialog.Close(DialogResult.Ok(Item));
        }

        protected void Cancel() => MudDialog.Cancel();
    }
}
