namespace CatalogoClientes.Models
{
    public class Cliente
    {
        public int Id { get; set; }
        public string Nombre { get; set; }
        public string Telefono { get; set; }
        public string NumeroCliente { get; set; }
        public string Correo { get; set; }
        public List<Direccion> Direcciones { get; set; } = new List<Direccion>();
    }
}

