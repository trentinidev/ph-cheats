# Trentini Cheats — Project Hospital

Mod de código (BepInEx 5 + HarmonyX) que adiciona um botão de **cheats** na barra inferior do
Project Hospital. O botão abre uma janela no mesmo estilo das janelas do jogo, com sete abas:
Destravar, Equipe, Pacientes, Economia, Construção, Diagnóstico e Necessidades.

Versão 1.0.0 · autor: trentini · textos em português do Brasil e inglês.

## Instalação

1. Tenha o **BepInEx 5 (x64)** instalado na pasta do jogo.
2. Copie a pasta `TrentiniCheats` (com `TrentiniCheats.dll`, `lang\` e `assets\`) para
   `<pasta do jogo>\BepInEx\plugins\TrentiniCheats\`.
3. Abra o jogo e carregue um hospital. O botão da varinha aparece à direita da barra inferior,
   entre o zoom e a lixeira. **Atalho: F9** (configurável; F8 não serve porque o jogo usa para o
   Modo Médico).

Para conferir: `BepInEx\LogOutput.log` deve ter a linha `Trentini Cheats 1.0.0 carregado.`

## Configuração e persistência

Tudo fica em `BepInEx\config\trentinidev.cheats.cfg` e vale para **todos os saves**: sobrevive a
fechar o jogo, carregar outro save ou começar um hospital novo. Os valores são reaplicados
sozinhos a cada meio segundo, então também prevalecem sobre mods de XML. Ações imediatas (dar
dinheiro, gerar pacientes, destravar) não são estado e não se repetem.

| Seção | Opções |
|---|---|
| `[Interface]` | `Atalho` (F9), `Idioma` (`auto`, `ptbr`, `en`) |
| `[Economia]` | multiplicador de pagamento ligado/valor |
| `[Pacientes]` | tipo de chegada, fluxo, pausar chegadas, paciência, sem mortes |
| `[Destravar]` | horas paradas para "Destravar tudo" |
| `[Equipe]` `[Construcao]` `[Diagnostico]` `[Necessidades]` | os interruptores de cada aba |
| `[Depuracao]` | `DespejarInterface` (grava a estrutura da interface; deixe desligado) |

Os textos ficam em `lang\ptbr.txt` e `lang\en.txt` (formato `CHAVE=Texto`). Para traduzir para
outro idioma, crie `lang\<código>.txt` e escolha o código em `Idioma`.

## Cheats

### Destravar (engrenagem)
Age sobre o personagem selecionado no mapa.
- **Destravar selecionado** (funcionário ou paciente): interrompe os procedimentos de que ele
  participa (o exame/tratamento volta para a frente da fila do paciente), solta reservas e uso de
  objetos (resolve o loop de lavar as mãos), reseta a IA e o leva ao ladrilho livre mais próximo.
  Internado volta para a cama.
- **Forçar alta**: internado vai ao ponto em que o médico libera e o jogo completa a alta (paga e
  conta como tratado/liberado, não como morte nem "não tratado"). Ambulatório vai embora.
- **Cancelar em andamento**: cancela inclusive o procedimento "laranja" que o jogo bloqueia.
  **Cancelar todos** também limpa os planejados.
- **Resetar sala** (a sala onde está o personagem selecionado): interrompe os procedimentos da sala
  e solta reservas de equipamento e cadeiras sem demolir nada.
- **Destravar tudo**: procura quem está parado na mesma ação há mais de N horas do jogo (3 por
  padrão), mostra quantos e quem, e só age depois de **Destravar todos**.

### Equipe (médico)
- Traços do funcionário selecionado: remover e adicionar (os que o jogo permite para o cargo).
- **Treinar ao máximo** (selecionado ou departamento): nível máximo pelo próprio sistema de
  experiência do jogo (com as especializações), habilidades em 5 e treinamento concluído.
- **Agência grátis**: trocar candidatos e revelar traços sem cobrar.
- **Contratação personalizada**: cargo (com a especialização) entre os que a agência oferece no
  departamento ativo, nível, turno e traços; o contratado chega andando e escolhe o posto.

### Pacientes (pessoa andando)
- **Gerar pacientes** (1/10/20/50/100 ou quantidade livre; andando, ambulância ou misto). Chegam
  pela borda do mapa e entram no fluxo normal. A doença é sorteada só entre as que o hospital
  trata agora (departamento funcionando, exame possível para cada sintoma principal, todos os
  tratamentos com sala, equipamento e profissional qualificado), com os pesos do jogo e lendo
  tudo do banco de dados (departamentos de mods como o HAO entram sozinhos). Dois por frame.
- **Controle de chegada**: 0% a 300% do fluxo normal (vale a partir do dia seguinte) e **Pausar
  chegadas** (na hora; os gerados pelo mod continuam vindo).
- **Paciência**: os três tempos do `Tweakables.xml` (tempo até ir embora, aviso, espera máxima).
- **Sem mortes**: chance mínima de sobreviver a um colapso (100% = ninguém morre). O jogo não tem
  "vida": a morte só acontece num colapso.

### Economia ($)
- Adicionar dinheiro (+10K, +100K, +1M ou valor livre, inclusive negativo) e definir o saldo.
  Mexe direto no saldo: não entra nas estatísticas de receita nem dá conquista.
- **Multiplicador de pagamento dos pacientes** (`TWEAKABLE_PATIENT_PAYMENTS_PERCENT`): 1x, 2x, 3x,
  6x, 10x ou valor livre. Mostra o valor vanilla, o dos mods de XML e o que está em efeito.
  Substitui o mod "3x Money".

### Construção (martelo)
- **Construção grátis**, mesmo com saldo negativo. Não fica gravada no save: ao salvar, o mod
  grava o valor original do hospital.
- Construção instantânea: o jogo já constrói na hora (não há tempo de obra para pular).

### Diagnóstico (?)
- **Revelar diagnóstico**: mostra na janela a doença real do paciente selecionado.
- **Resultado instantâneo**: o teste na máquina do laboratório termina na hora e raio-X,
  tomografia, ressonância e coletas levam um décimo do tempo.

### Necessidades (xícara)
- **Congelar** fome, bexiga e cansaço, separado para equipe e pacientes.
- **Velocidade de caminhada** de 0,5x a 5x, separada para equipe e pacientes, independente da
  velocidade do jogo.

## Compatibilidade

Feito e testado junto com os mods de código do Loupito75 (Hospital Traffic Control, Shift
Handover, Care Level Transfer, EMS, Patient Life, Porters, Flow Optimizer, Runtime Optimizer,
Fixes, Always Lit, Radio, Mod Update Checker) e o Smarter Diagnosis and Treatment, mais os mods
de XML HAO, Community Resource Pack, Medical Checkups, More Levels e Additional Insurance
Companies.

- Só patches pontuais (Prefix/Postfix), nenhum método do jogo substituído inteiro, nenhum arquivo
  do jogo ou de outro mod alterado.
- As ações de destravar usam os métodos do próprio jogo (`SwitchState`, `SetReserved`,
  `CancelReservation`...), que é onde o Hospital Fixes e o Flow Optimizer atuam: eles enxergam a
  mudança e nada é corrigido duas vezes.
- Necessidades são zeradas no valor, sem interceptar o `CheckNeeds` que o Patient Life, o Shift
  Handover e o Smarter Diagnosis alteram.
- Departamentos, doenças, traços e cargos vêm do banco de dados do jogo, sem listas fixas.
- "Troca de turno sem buraco" ficou de fora de propósito: o Shift Handover já resolve.
- O mod "3x Money" pode ser removido: o multiplicador de pagamento faz o mesmo e prevalece sobre ele.

Métodos alterados: `Hospital.Spend`, `InsuranceCompany.CalculatePatientCounts`,
`BehaviorPatient.UpdateStateSpawned`, `BehaviorPatient.TriggerDeath`, `LabProcedure.Update`,
`ProcedureScript.GetActionTime`, `InGameMenuController.Save` e as cinco versões de
`GetSpeedModifier`.

## Onde ver erros

- `<pasta do jogo>\BepInEx\LogOutput.log` — linhas com `Trentini Cheats`; cada ação deixa uma linha.
- `%USERPROFILE%\AppData\LocalLow\Oxymoron Games\Project Hospital\output_log.txt` — log do jogo.

## Compilar

Requer o .NET SDK (8 ou mais novo); o projeto compila para .NET 3.5, o perfil do jogo.

```powershell
dotnet build -c Release
```

Compila e copia a DLL, `lang\` e `assets\` para `BepInEx\plugins\TrentiniCheats`. Se o jogo estiver
em outra pasta: `dotnet build -c Release -p:GameDir="D:\...\Project Hospital"`.

## Publicar na Oficina

```powershell
powershell -ExecutionPolicy Bypass -File packaging\build-workshop.ps1 -InstallToAddons
```

Monta `dist\workshop\TrentiniCheats\` (mesmo formato dos mods do Loupito75: DLL, `lang\`,
`assets\`, `Database\ModAddon.xml`, `preview.png`, `INSTALL.txt`), gera
`dist\TrentiniCheats-<versão>.zip` e, com `-InstallToAddons`, copia a pasta para
`ProjectHospital_Data\StreamingAssets\Addons\TrentiniCheats\`, de onde o menu **Oficina** do jogo
publica. Na primeira publicação o jogo cria `steam_workshop_id.txt` nessa pasta; o script o
preserva nas atualizações. A descrição sugerida para a página está em
`packaging\workshop-description.txt`.

A versão fica só em `<Version>` do `TrentiniCheats.csproj`. `packaging\make-preview.ps1` refaz o
`preview.png` a partir do ícone.

## Estrutura

- `src\Plugin.cs` — entrada do BepInEx, configuração e laço de atualização.
- `src\Cheats\` — a lógica de cada cheat e os patches Harmony.
- `src\UI\` — botão, janela (clone da janela de Estatísticas) e controles; `Pages\` tem uma página por aba.
- `docs\MAPA_DO_CODIGO.md` — onde cada sistema mora no código do jogo.

## Histórico

- **1.0.0** — sete abas completas: Destravar, Equipe, Pacientes, Economia, Construção,
  Diagnóstico e Necessidades; ícone da varinha; pacote da Oficina.
