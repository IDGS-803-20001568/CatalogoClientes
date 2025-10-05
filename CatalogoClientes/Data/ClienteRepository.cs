using CatalogoClientes.Models;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Threading.Tasks;
namespace CatalogoClientes.Data
{
    public class ClienteRepository
    {
        private readonly string _connectionString;
        public ClienteRepository(IConfiguration config)
        {
            _connectionString = config.GetConnectionString("DefaultConnection");
        }

        public async Task<int> CreateAsync(Cliente cliente)
        {
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            using var tran = conn.BeginTransaction();
            try
            {
                using var cmd = new SqlCommand("sp_InsertarCliente", conn, tran) { CommandType = CommandType.StoredProcedure };
                cmd.Parameters.AddWithValue("@Nombre", cliente.Nombre ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@Telefono", cliente.Telefono ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@NumeroCliente", cliente.NumeroCliente ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@Correo", cliente.Correo ?? (object)DBNull.Value);
                var outId = new SqlParameter("@IdCliente", SqlDbType.Int) { Direction = ParameterDirection.Output };
                cmd.Parameters.Add(outId);

                await cmd.ExecuteNonQueryAsync();
                int newId = (int)outId.Value;

                foreach (var d in cliente.Direcciones ?? new List<Direccion>())
                {
                    using var cmdDir = new SqlCommand("sp_InsertarDireccion", conn, tran) { CommandType = CommandType.StoredProcedure };
                    cmdDir.Parameters.AddWithValue("@ClienteId", newId);
                    cmdDir.Parameters.AddWithValue("@Calle", d.Calle ?? (object)DBNull.Value);
                    cmdDir.Parameters.AddWithValue("@Colonia", d.Colonia ?? (object)DBNull.Value);
                    cmdDir.Parameters.AddWithValue("@Comentarios", d.Comentarios ?? (object)DBNull.Value);
                    var outDir = new SqlParameter("@IdDireccion", SqlDbType.Int) { Direction = ParameterDirection.Output };
                    cmdDir.Parameters.Add(outDir);
                    await cmdDir.ExecuteNonQueryAsync();
                    d.Id = (int)outDir.Value;
                }

                tran.Commit();
                return newId;
            }
            catch
            {
                tran.Rollback();
                throw;
            }
        }

        public async Task UpdateAsync(Cliente cliente)
        {
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            using var tran = conn.BeginTransaction();
            try
            {
                // 1) Actualizar cliente
                using var cmd = new SqlCommand("sp_ActualizarCliente", conn, tran) { CommandType = CommandType.StoredProcedure };
                cmd.Parameters.AddWithValue("@IdCliente", cliente.Id);
                cmd.Parameters.AddWithValue("@Nombre", cliente.Nombre ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@Telefono", cliente.Telefono ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@NumeroCliente", cliente.NumeroCliente ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@Correo", cliente.Correo ?? (object)DBNull.Value);
                await cmd.ExecuteNonQueryAsync();

                // 2) Obtener direcciones actuales del cliente (IDs)
                var existingIds = new List<int>();
                using (var cmdExist = new SqlCommand("sp_ListarDireccionesPorCliente", conn, tran) { CommandType = CommandType.StoredProcedure })
                {
                    cmdExist.Parameters.AddWithValue("@ClienteId", cliente.Id);
                    using var rdr = await cmdExist.ExecuteReaderAsync();
                    while (await rdr.ReadAsync())
                    {
                        existingIds.Add(Convert.ToInt32(rdr["Id"]));
                    }
                }

                // 3) Insertar/Actualizar las enviadas y quitar las que faltan
                var sentIds = new List<int>();
                foreach (var d in cliente.Direcciones ?? new List<Direccion>())
                {
                    if (d.Id == 0)
                    {
                        using var cmdIns = new SqlCommand("sp_InsertarDireccion", conn, tran) { CommandType = CommandType.StoredProcedure };
                        cmdIns.Parameters.AddWithValue("@ClienteId", cliente.Id);
                        cmdIns.Parameters.AddWithValue("@Calle", d.Calle ?? (object)DBNull.Value);
                        cmdIns.Parameters.AddWithValue("@Colonia", d.Colonia ?? (object)DBNull.Value);
                        cmdIns.Parameters.AddWithValue("@Comentarios", d.Comentarios ?? (object)DBNull.Value);
                        var outId = new SqlParameter("@IdDireccion", SqlDbType.Int) { Direction = ParameterDirection.Output };
                        cmdIns.Parameters.Add(outId);
                        await cmdIns.ExecuteNonQueryAsync();
                        d.Id = (int)outId.Value;
                        sentIds.Add(d.Id);
                    }
                    else
                    {
                        using var cmdUpd = new SqlCommand("sp_ActualizarDireccion", conn, tran) { CommandType = CommandType.StoredProcedure };
                        cmdUpd.Parameters.AddWithValue("@IdDireccion", d.Id);
                        cmdUpd.Parameters.AddWithValue("@Calle", d.Calle ?? (object)DBNull.Value);
                        cmdUpd.Parameters.AddWithValue("@Colonia", d.Colonia ?? (object)DBNull.Value);
                        cmdUpd.Parameters.AddWithValue("@Comentarios", d.Comentarios ?? (object)DBNull.Value);
                        await cmdUpd.ExecuteNonQueryAsync();
                        sentIds.Add(d.Id);
                    }
                }

                // 4) Eliminar las direcciones que estaban y ahora no se enviaron
                foreach (var idExist in existingIds)
                {
                    if (!sentIds.Contains(idExist))
                    {
                        using var cmdDel = new SqlCommand("sp_EliminarDireccion", conn, tran) { CommandType = CommandType.StoredProcedure };
                        cmdDel.Parameters.AddWithValue("@IdDireccion", idExist);
                        await cmdDel.ExecuteNonQueryAsync();
                    }
                }

                tran.Commit();
            }
            catch
            {
                tran.Rollback();
                throw;
            }
        }

        public async Task DeleteAsync(int id)
        {
            using var conn = new SqlConnection(_connectionString);
            using var cmd = new SqlCommand("sp_EliminarCliente", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@IdCliente", id);
            await conn.OpenAsync();
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<Cliente> GetByIdAsync(int id)
        {
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            Cliente cliente = null;
            using (var cmd = new SqlCommand("sp_ObtenerCliente", conn) { CommandType = CommandType.StoredProcedure })
            {
                cmd.Parameters.AddWithValue("@IdCliente", id);
                using var rdr = await cmd.ExecuteReaderAsync();
                if (await rdr.ReadAsync())
                {
                    cliente = new Cliente
                    {
                        Id = Convert.ToInt32(rdr["Id"]),
                        Nombre = rdr["Nombre"]?.ToString(),
                        Telefono = rdr["Telefono"]?.ToString(),
                        NumeroCliente = rdr["NumeroCliente"]?.ToString(),
                        Correo = rdr["Correo"]?.ToString()
                    };
                }
            }

            if (cliente != null)
            {
                cliente.Direcciones = new List<Direccion>();
                using var cmdDir = new SqlCommand("sp_ListarDireccionesPorCliente", conn) { CommandType = CommandType.StoredProcedure };
                cmdDir.Parameters.AddWithValue("@ClienteId", cliente.Id);
                using var rdr2 = await cmdDir.ExecuteReaderAsync();
                while (await rdr2.ReadAsync())
                {
                    cliente.Direcciones.Add(new Direccion
                    {
                        Id = Convert.ToInt32(rdr2["Id"]),
                        ClienteId = Convert.ToInt32(rdr2["ClienteId"]),
                        Calle = rdr2["Calle"]?.ToString(),
                        Colonia = rdr2["Colonia"]?.ToString(),
                        Comentarios = rdr2["Comentarios"]?.ToString()
                    });
                }
            }
            return cliente;
        }

        public async Task<List<Cliente>> GetAllAsync()
        {
            var lista = new List<Cliente>();
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            using var cmd = new SqlCommand("sp_ListarClientes", conn) { CommandType = CommandType.StoredProcedure };
            using var rdr = await cmd.ExecuteReaderAsync();
            while (await rdr.ReadAsync())
            {
                lista.Add(new Cliente
                {
                    Id = Convert.ToInt32(rdr["Id"]),
                    Nombre = rdr["Nombre"]?.ToString(),
                    Telefono = rdr["Telefono"]?.ToString(),
                    NumeroCliente = rdr["NumeroCliente"]?.ToString(),
                    Correo = rdr["Correo"]?.ToString()
                });
            }

            // Para cada cliente, traer direcciones (N+1; aceptable en pruebas)
            foreach (var c in lista)
            {
                c.Direcciones = new List<Direccion>();
                using var cmdDir = new SqlCommand("sp_ListarDireccionesPorCliente", conn) { CommandType = CommandType.StoredProcedure };
                cmdDir.Parameters.AddWithValue("@ClienteId", c.Id);
                using var rdr2 = await cmdDir.ExecuteReaderAsync();
                while (await rdr2.ReadAsync())
                {
                    c.Direcciones.Add(new Direccion
                    {
                        Id = Convert.ToInt32(rdr2["Id"]),
                        ClienteId = Convert.ToInt32(rdr2["ClienteId"]),
                        Calle = rdr2["Calle"]?.ToString(),
                        Colonia = rdr2["Colonia"]?.ToString(),
                        Comentarios = rdr2["Comentarios"]?.ToString()
                    });
                }
            }

            return lista;
        }
    }
}
