using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Blazored.LocalStorage;
using Microsoft.AspNetCore.Components.Authorization;
using MediatR;
using BsOperaciones.Application.Features.Admin.Queries;
using Modelo.Admin;
using Modelo.Interfaces;
using Modelo.Entidades;

namespace BsOperaciones.Application.Extensions
{
    public class CustomAuthenticationStateProvider : AuthenticationStateProvider
    {
        private ILocalStorageService _localStorageService { get; }
        private readonly IMediator _Mediator;
        private readonly IUserInfo _Iuser;

        private string? _cachedToken;
        private AuthenticationState? _cachedState;
        private DateTime _cachedAtUtc = DateTime.MinValue;
        private Task<AuthenticationState>? _inflightAuthTask;

        public CustomAuthenticationStateProvider(
            ILocalStorageService localStorageService,
            IMediator mediator,
            IUserInfo Iuser)
        {
            _localStorageService = localStorageService;
            _Mediator = mediator;
            _Iuser = Iuser;
        }

        public override Task<AuthenticationState> GetAuthenticationStateAsync()
        {
            if (_inflightAuthTask != null && !_inflightAuthTask.IsCompleted)
            {
                return _inflightAuthTask;
            }

            _inflightAuthTask = ResolveAuthenticationStateInternalAsync();
            return _inflightAuthTask;
        }

        private async Task<AuthenticationState> ResolveAuthenticationStateInternalAsync()
        {
            try
            {
                var accessToken = await _localStorageService.GetItemAsync<string>("accessToken");

                if (string.IsNullOrWhiteSpace(accessToken))
                {
                    _cachedToken = null;
                    _cachedState = null;
                    _Iuser.SetUserInfo(new User());
                    _Iuser.SetMenu(0);
                    _Iuser.SetPermisos(new Menus());
                    return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
                }

                // Reutilizar estado autenticado reciente (evita 20+ llamadas HTTP simultáneas por cada AuthorizeView)
                if (_cachedState != null
                    && string.Equals(_cachedToken, accessToken, StringComparison.Ordinal)
                    && _cachedState.User?.Identity?.IsAuthenticated == true
                    && (DateTime.UtcNow - _cachedAtUtc).TotalSeconds < 60)
                {
                    return _cachedState;
                }

                RefreshRequest model = new RefreshRequest { AccessToken = accessToken };
                var response = await _Mediator.Send(new GetUserByAccessTokenQuery(model));

                if (!response.Respuesta.ExisteError && response.Model != null)
                {
                    _Iuser.SetUserInfo(response.Model);
                    var identity = GetClaimsIdentity(response.Model);
                    var state = new AuthenticationState(new ClaimsPrincipal(identity));
                    _cachedToken = accessToken;
                    _cachedState = state;
                    _cachedAtUtc = DateTime.UtcNow;
                    return state;
                }

                // Si hubo hipo momentáneo de red pero ya existía sesión válida en memoria para el mismo token, conservarla
                if (_cachedState != null
                    && string.Equals(_cachedToken, accessToken, StringComparison.Ordinal)
                    && _cachedState.User?.Identity?.IsAuthenticated == true
                    && !(response.Respuesta?.MensajeError?.Contains("401", StringComparison.OrdinalIgnoreCase) ?? false))
                {
                    return _cachedState;
                }

                _cachedToken = null;
                _cachedState = null;
                return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
            }
            finally
            {
                _inflightAuthTask = null;
            }
        }

        public async Task MarkUserAsAuthenticated(UserWithToken user)
        {
            await _localStorageService.SetItemAsync("accessToken", user.AccessToken);
            await _localStorageService.SetItemAsync("refreshToken", user.RefreshToken);

            _Iuser.SetUserInfo(user);
            var identity = GetClaimsIdentity(user);
            var claimsPrincipal = new ClaimsPrincipal(identity);
            var state = new AuthenticationState(claimsPrincipal);

            _cachedToken = user.AccessToken;
            _cachedState = state;
            _cachedAtUtc = DateTime.UtcNow;

            NotifyAuthenticationStateChanged(Task.FromResult(state));
        }

        public async Task MarkUserAsLoggedOut()
        {
            await _localStorageService.RemoveItemAsync("refreshToken");
            await _localStorageService.RemoveItemAsync("accessToken");

            _cachedToken = null;
            _cachedState = null;
            _cachedAtUtc = DateTime.MinValue;

            var identity = new ClaimsIdentity();
            var user = new ClaimsPrincipal(identity);

            NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(user)));
        }

        private ClaimsIdentity GetClaimsIdentity(User user)
        {
            var claimsIdentity = new ClaimsIdentity();

            if (user != null)
            {
                var userNameOrEmail = !string.IsNullOrWhiteSpace(user.email) ? user.email : (!string.IsNullOrWhiteSpace(user.username) ? user.username : "user");
                var navMenu = !string.IsNullOrWhiteSpace(user.nav_menu) ? user.nav_menu : "[]";

                string roleLabel = !string.IsNullOrWhiteSpace(user.grupo_nombre)
                    ? user.grupo_nombre
                    : (!string.IsNullOrWhiteSpace(user.rol_nombre)
                        ? user.rol_nombre
                        : user.grupoid switch
                        {
                            4 => "Administrador",
                            3 => "Oficial Bussersa",
                            5 => "Oficial de Facturación",
                            7 => "Supervisor",
                            8 => "Coordinador OPM",
                            _ => "Colaborador"
                        });

                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.Name, userNameOrEmail),
                    new Claim(ClaimTypes.Role, roleLabel),
                    new Claim("GroupId", user.grupoid.ToString()),
                    new Claim("UserMenu", navMenu)
                };

                if (user.grupoid == 4)
                {
                    claims.Add(new Claim(ClaimTypes.Role, "Admin"));
                }

                claimsIdentity = new ClaimsIdentity(claims, "apiauth_type");
            }

            return claimsIdentity;
        }
    }
}
