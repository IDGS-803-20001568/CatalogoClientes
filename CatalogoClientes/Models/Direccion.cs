namespace CatalogoClientes.Models
{
    public class Direccion
    {
        public int Id { get; set; }
        public int ClienteId { get; set; }
        public string Calle { get; set; }
        public string Colonia { get; set; }
        public string Comentarios { get; set; }
    }
}
