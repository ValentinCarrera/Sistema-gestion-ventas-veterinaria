using System.ComponentModel.DataAnnotations;
using Veterinaria_AppWeb.Models;

namespace Veterinaria_AppWeb.ViewModels
{
    // Acepta solo las alícuotas definidas en AlicuotasIVA.Permitidas
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class AlicuotaIVAPermitidaAttribute : ValidationAttribute
    {
        public AlicuotaIVAPermitidaAttribute()
        {
            ErrorMessage = "La alícuota de IVA debe ser "
                + string.Join(" / ", AlicuotasIVA.Permitidas.Select(AlicuotasIVA.Texto));
        }

        public override bool IsValid(object? value) =>
            value is decimal alicuota && AlicuotasIVA.Permitidas.Contains(alicuota);
    }
}
