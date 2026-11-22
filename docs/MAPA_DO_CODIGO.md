# Mapa do código — Project Hospital

Guia de onde cada sistema mora no `Assembly-CSharp.dll`, levantado para o mod Cheats.
Versão analisada: build do jogo de 10/11/2026, Unity **2018.2.17**, Mono com perfil
**.NET 3.5** (`mscorlib 2.0`). BepInEx **5.4.23.6** com HarmonyX.

Como foi feito: `ilspycmd -p -o <saída> -r <Managed> Assembly-CSharp.dll` (798 arquivos).
Os números de linha abaixo são do código descompilado e mudam a cada atualização do jogo:
procure pelo **nome do método**, não pela linha.

A maior parte do jogo está no namespace `Lopital`. A interface (MonoBehaviours de painel)
fica no namespace global.

---

## 1. Barra inferior (HUD)

**Classe:** `MainPanelController` (singleton em `MainPanelController.sm_instance`).
Não cria os botões por código: eles vêm prontos da cena `main_scene_default`, e a classe
só guarda referências públicas (`GameObject`) e liga os cliques em `Start()`.

| Campo | O que é |
|---|---|
| `m_zoomInButton`, `m_zoomOutButton` | lupas + e − |
| `m_transparentObjectsButton`, `m_transparentWindowsButton` | lupas de transparência (à direita do zoom) |
| `m_floorUpButton`, `m_floorDownButton`, `m_rotateCCWButton`, `m_rotateCWButton` | andares e rotação |
| `m_buttonTime0x/1x/4x/10x`, `m_stepOneHourButton` | velocidade |
| `m_buttonHospitalManagement*` | botões da esquerda que abrem a janela de Estatísticas |
| `m_panelHospitalManagement` | **a janela de Estatísticas** (GameObject) |
| `m_balanceText`, `m_timeText` | saldo e relógio |

**Botão padrão:** `IconButtonController` + `UnityEngine.UI.Button` + uma `Image` filha.
- Ícone por número: `m_iconIndex` / `SetIcon(int)` ou `SetIcon(Sprite)`.
- Clique: `SetOnClickedDelegate(delegate)` (o delegate **não** é serializado, então um clone
  nasce sem clique) e `RemoveOnClickDelegate()`.
- Tooltip: `SetTextLocID(texto, directText: true)` aceita texto direto, sem tabela de strings.
- Ao passar o mouse, escala 1.1×. Inativo: `SetInactive(true)`.

**Ícones:** `IconManager.Instance.GetIcon(int)`. Atlas único
`StreamingAssets/Textures/ui/icons.png` (2048×6144), grade de 32×96 células de 64 px.
Número = `linha * 32 + coluna`, com a linha 0 no topo da imagem. A textura é carregada
como **não legível** (`Apply(..., makeNoLongerReadable: true)`): dá para criar `Sprite`
a partir dela, mas não dá para ler pixels.

Ícones úteis: 1024 botão quadrado vazio · 57/58 alfinete solto/fixo · 37/38 lixeira ·
186/187 marcado/desmarcado · 169/170 aviso amarelo/vermelho.
Pares de aba (claro = inativa, escuro = ativa): 224/225 departamento · 226/227 convênio ·
228/229 dinheiro · 230/231 estatística · 77/78 ambulância · 241/242 médico · 243/244 enfermeira ·
245/246 laboratório · 247/248 zelador · 34/33 engrenagem · 28/27 martelo · 273/272 interrogação.
Glifos com versão escura/branca: 184/183 pessoa andando, 367/368 enfermeira.

## 2. Janela padrão (Estatísticas)

**Classe:** `HospitalManagementPanelController`, no GameObject
`MainPanelController.sm_instance.m_panelHospitalManagement`. Singleton criado no `Awake`
(**destrói qualquer segunda instância**: clonar o objeto ativo apaga o clone).

Componentes da janela:
- `DraggablePanelController`: arrastar, `m_buttonPin` (fixar, ícones 57/58), `MoveToFront()`,
  fecha com Esc/Delete se não estiver fixada.
- `ClosablePanelController` (em outras janelas): `m_closeButton` → `SetActive(false)`.

Referências da janela (campos públicos):
`m_icon` (ícone grande do cabeçalho) · `m_textHospitalName` (título grande) ·
`m_textCurrentSheet` (subtítulo) · `m_closeButton` · `m_nameHospitalButton` (lápis) ·
abas `m_tabButtonDepartments/Insurance/Statistics/Budget/Ambulances` ·
conteúdos `m_tabDepartments/...` · extras à direita `m_buttonPatientsTable`,
`m_buttonEmployeesTable`, `m_techTreeButton`, `m_buttonPurchaseAmbulances`,
`m_controlAllDeliveredPatientsButton`.

Layout (`UpdateSize`): altura da janela = altura do conteúdo + **155**; o conteúdo fica
ancorado no topo em `y = −altura/2 − 165`.

Textos: `UnityEngine.UI.Text` (não TextMeshPro). Localização:
`StringTable.GetInstance().GetLocalizedText(id)`. Fonte: `UIManager.UpdateFont(go)` só
ajusta o estilo para idiomas asiáticos; a fonte vem do próprio `Text` do prefab.

## 3. Dinheiro e transações

- Saldo: `Hospital.Instance.m_state.m_budget.m_currentBalance` (`int`).
- Entradas: `Hospital.Pay(int, PaymentCategory)` (e `Department.Pay(..., Entity)`, que
  registra a estatística do departamento e chama `Hospital.Pay`).
- Saídas: `Hospital.Spend(int, ExpenseCategory)`. Construção usa `ExpenseCategory.BUILDING`,
  e é ignorada quando `m_state.m_hospitalConfiguration.m_freeBuilding` está ligado.
- Reputação cai com saldo < −5.000 (−1) e < −100.000 (−2): `Hospital.GetBudgetReputationModifier`.
- `Budget.CanAfford...` (Budget.cs ~51): `m_currentBalance > 0 || m_freeBuilding`.

## 4. Tweakables

- Classes: `GameDBTweakableInt`, `GameDBTweakableFloat`, `GameDBTweakableString`
  (herdam `DatabaseEntry`). Valor em `Value { get; private set; }`.
- Leitura: `Database.Instance.GetEntry<GameDBTweakableInt>("ID").Value`.
- Escrita em tempo de execução: só por reflexão (setter privado) ou pelo backing field
  `<Value>k__BackingField`.
- **O jogo lê o valor a cada uso** (não guarda cópia), então alterar o banco vale na hora.
- Mods de XML sobrescrevem o valor quando o banco é lido (`Database.ReadFiles`, que vários
  mods do Loupito75 também usam como gancho). Para prevalecer, o Cheats reescreve o valor
  depois da leitura e a cada carregamento de save.

Tweakables relevantes:
| ID | Tipo | Uso |
|---|---|---|
| `TWEAKABLE_PATIENT_PAYMENTS_PERCENT` | int | `BehaviorPatient.GetInsurancePayment` (multiplica o pagamento do convênio) |
| `TWEAKABLE_PATIENT_LEAVE_TIME_HOURS` | float | tempo total até o paciente ir embora |
| `TWEAKABLE_PATIENT_LEAVE_WARNING_HOURS` | float | aviso antes de ir embora |
| `TWEAKABLE_PATIENT_MAX_WAIT_TIME_HOURS` | float | espera contínua máxima |
| `TWEAKABLE_INAPPLICABLE_DIAGNOSES_PERCENT` | int | chance de gerar doença de departamento fechado |
| `CLINIC_REFERRAL_PATIENTS_PERCENT` | int | chance do paciente vir encaminhado direto ao departamento |

## 5. Geração (spawn) de pacientes

Fluxo diário:
1. `InsuranceManager.SpawnPatients(bool)` → para cada convênio visível e contratado:
2. `InsuranceCompany.CalculatePatientCounts(bool)` define `m_patientsSpawnedToday` (andando) e
   `m_immobileSpawnedToday` (ambulância), com prestígio e eventos. **Ponto do "Controle de
   chegada"** (Postfix multiplicando os dois campos).
3. `InsuranceCompany.RespawnOutpatients/RespawnImmobilePatients` → `AddGeneratedPatient`
   cria o paciente já no dia, com hora de chegada (`m_fVisitTime`, de `GetVisitTime`) e estado
   `PatientState.Spawned`. Ele aparece de fato quando chega a hora (`BehaviorPatient.UpdateStateSpawned`).

Onde nascem: `MapScriptInterface.Instance.GetRandomSpawnPosition()` → um dos
`Hospital.Instance.GetGroundFloor().m_spawners` (borda do mapa).

Criação: `LopitalEntityFactory.CreateCharacterPatient(Floor, Vector2i, PatientMobility)`
sorteia a doença, e a sobrecarga
`CreateCharacterPatient(Floor, Vector2i, GameDBMedicalCondition, PatientMobility, GameDBInsuranceCompany, ...)`
**recebe a doença pronta** (é a que o "Gerar pacientes" vai usar). Depois:
`floor.AddCharacter(entity)`.

Sorteio do diagnóstico (`BehaviorPatient.RandomizeMedicalCondition` → `TryToCreateMedicalCondition`):
1. departamento: `Hospital.GetRandomDepartmentWithDiagnoses(mobilidade)`, ponderado por
   `GameDBDepartment.PatientGenerationWeight`, só departamentos **abertos** (`!IsClosed()`) que
   aceitam ambulatório/internação;
2. doença: `departmentType.DiagnosisRandomizerMobile / Clinic / Immobile / Helicopter`
   (`WeightedRandomizer`, pesos do banco), ignorando `GameDBMedicalCondition.Disabled`.

Tudo vem do banco, inclusive departamentos de mods (HAO etc.).

Mobilidade: `PatientMobility.MOBILE` (anda até a clínica), `IMOBILE` (ambulância),
`HELICOPTER`. Paciente de ambulância exige ambulância e departamento com internação
(`AmbulanceManager.Instance.GetAmbulanceCount()`, `Hospital.HasAnyInpatientDepartment()`).

## 6. Funcionários

- Habilidades: `EmployeeComponent` → `SkillSet` (`m_qualifications`, `m_specialization1/2`);
  `Skill.m_level` (float), `Skill.AddPoints`.
- Traços: `PerkComponent.m_perkSet` (`PerkSet.m_perks: List<Perk>`), `HasPerk`, `RemovePerk`,
  `RevealPerk`; banco `GameDBPerk`.
- Necessidades: `Mood.m_needs: List<Need>`; `Need.m_currentValue` (0–100; crítico 80,
  satisfeito 50). Verificação em `Behavior*.CheckNeeds` (patcheado por Patient Life, Shift
  Handover e Smarter Diagnosis: o Cheats deve zerar o valor, não interceptar o `CheckNeeds`).
- Agência: `HiringManager` (`GenerateAvailableCharacters`, `Hire`). A troca de candidatos
  cobra 2.500 em `HiringPanelController` (~182, `Spend(2500, HIRING_AGENCY)`).

## 7. Velocidade de caminhada

`WalkComponent`: constantes `WALK_SPEED 1.75`, `RUN_SPEED 2.85`, `SLOW_SPEED 0.6`.
A velocidade final é `1.75 * m_state.m_speedMultiplier`, e o multiplicador vem de
`Behavior.GetSpeedModifier()` (copiado no início de cada caminhada). Ponto do cheat:
Postfix em `GetSpeedModifier` (o Shift Handover só **lê** esse valor para estimar tempo).

## 8. Procedimentos, hospitalização e alta

- Fila de procedimentos: `ProcedureComponent` (`m_state.m_procedureQueue`,
  `CancelReservation`, `ClearPlannedProcedures`, `CancelPlannedHospitalizations`).
- Laboratório: `LabProcedure` / `LabProcedureManager` (`m_durationHours`, `m_timeInState`,
  `Finish()`).
- Internação: `HospitalizationComponent.SwitchState(HospitalizationState)`.
- Saída do paciente: `BehaviorPatient.Leave(pay, ...)`, `SendHome()`, `Die()`, `TriggerDeath()`.
- **Morte:** não existe "vida" numérica. O paciente entra em colapso e o jogo sorteia
  `m_state.m_willSurviveCollapse` em `BehaviorPatient.WillSuriveCollapse(...)` (sic).

## 9. Construção

- Custo: `MapEditorController` chama `Hospital.Spend(custo, ExpenseCategory.BUILDING)`.
- Construção livre do sandbox: `Hospital.Instance.m_state.m_hospitalConfiguration.m_freeBuilding`
  (gravado no save; checado em `Hospital.Spend`, `Hospital.Pay`, `Budget` e em `Floor`).
- **Não há tempo de construção** no código: nenhuma planta, obra ou progresso. Construir é
  instantâneo no jogo base.

## 10. Seleção e ciclo do jogo

- Personagem selecionado: `CharacterPanelController.Instance.Character` (com o painel ativo).
- Sala selecionada: `MapEditorUIController.Instance.m_roomPanel` → `RoomPanelController.m_room`.
- Carregar save: `InGameMenuController.Load(arquivo, addon)` reconstrói o hospital **sem
  recarregar a cena**. Voltar ao menu carrega `title_screen`.

## 11. Compatibilidade com os mods instalados

O que cada mod de código altera e que encosta no Cheats:

| Mod | Alvos que importam aqui |
|---|---|
| Hospital Fixes | Postfix em `MainPanelController.Start` (botões de transparência); comportamento de médicos, enfermeiros, laboratório e zelador |
| Flow Optimizer | `LabProcedureManager`, `HospitalizationComponent`, busca de médico/laboratório |
| Patient Life | `CheckNeeds`, estados de internação |
| Shift Handover | `CheckNeeds` e estados de funcionários; lê `GetSpeedModifier` |
| Porters / Runtime Optimizer | `HiringManager.GenerateAvailableCharacters`, `EmployeesTable` |
| Smarter Diagnosis | `MedicalCondition.Diagnose`, painéis de diagnóstico e exames |
| Mod Update Checker | só a tela inicial; edita `*.Config.xml` dos mods do Loupito75, não `.cfg` do BepInEx |

Ninguém altera `HospitalManagementPanelController`, `IconButtonController`, `Hospital.Pay/Spend`,
`InsuranceCompany`, `CreateCharacterPatient` nem o tweakable de pagamento.

## 12. Descobertas durante a implementação

Coisas que só apareceram ao escrever e testar o mod (versão 1.0.0):

- **Ícones só depois do Start:** o `IconManager` termina de carregar depois do
  `MainPanelController.Start`. O botão é criado por verificação a cada frame, não por patch.
- **Clonar a janela:** `HospitalManagementPanelController.m_panel` é a própria janela, e o título
  grande é `m_textCurrentSheet` (o `m_textHospitalName` é a linha menor).
- **Clique atravessando:** janela nova precisa entrar em `MapEditorUIController.m_panelsBlockingInput`,
  senão o `IsMouseInUI` não a enxerga e o clique seleciona quem está no mapa atrás.
- **Controles próprios:** quem só implementa `IPointerClickHandler` perde o clique para a janela
  arrastável; precisa também de `IPointerDownHandler`.
- **Campos de texto:** `UIState.Dialog` bloqueia os atalhos (1–4, Delete, Esc), mas com ele o
  Enter confirma o diálogo da vez (`m_activeDialogType`); por isso o tipo vira `None` enquanto se
  digita, e a câmera (`CameraController.m_enabled`) é desligada.
- **F8** é o Modo Médico do jogo (DLC); o atalho do mod é F9.
- **Seleção:** no modo normal não existe sala selecionada; o painel de sala só abre no modo de
  gerenciamento. O "Resetar sala" usa a sala do personagem selecionado.
- **Paciente gerado:** criado com `CreateCharacterPatient(..., doença, mobilidade, convênio)`, estado
  `Spawned` e `m_fVisitTime` poucos minutos à frente; a janela de chegada do jogo é de 0,1 h.
  Ambulância exige convênio com `m_immobileSpawnedToday > 0`, senão o jogo manda embora.
- **Morte:** todo óbito passa por `BehaviorPatient.TriggerDeath` (chamado pelo script de colapso e
  pelo Smarter Diagnosis).
- **Alta limpa:** `HospitalizationState.WaitingToBeReleased` faz o jogo chamar o `SendHome` dele
  (paga e conta como tratado).
- **Procedimento "laranja":** é o `m_activeExamination`/tratamento ativo, com script em andamento.
- **Contratar direto:** `HiringManager.HiredCharacter` + `Hire(...)`; o departamento vem de
  `Hospital.m_activeDepartment` em `Floor.AddCharacter`. Subir o nível de médico para 4 usa o
  departamento do funcionário, então o nível é ajustado depois do `Hire`.
- **Nível máximo:** 5 para médicos e 3 para os demais cargos; habilidades vão até 5.
- **Construção grátis:** `m_freeBuilding` é gravado no save; o Prefix do `InGameMenuController.Save`
  grava o valor original.
- **Velocidade:** `GetSpeedModifier` tem cinco implementações independentes (nenhuma chama a base).
- **Oficina:** o menu do jogo publica a pasta `StreamingAssets\Addons\<pasta>` (precisa de
  `Database\ModAddon.xml` e `preview.png`) e grava ali o `steam_workshop_id.txt`.

## 13. Sistemas da v1.1

Levantamento feito antes da v1.1 (mesma build do jogo, 10/11/2026).

### 13.1 Desgaste de equipamento — existe no código, mas nunca é acionado
`TileObject.m_state.m_wear` (0–100), `ReduceDurability(float)` aumenta, `NeedsMaintenance()` a partir
de 50% de `GameDBObject.Durability`, `IsBroken()` em 100%, e o zelador conserta com `Repair()`
(`BehaviorJanitor`, ~347). Só objetos com `RequiresMaintenance` no banco. **Ninguém chama
`ReduceDurability`** (nem o jogo nem os mods instalados): na prática nada se desgasta, então o
cheat "equipamentos sem desgaste" não teria efeito.

### 13.2 Funcionários: satisfação, aumento e demissão
Satisfação = `MoodComponent.UpdateTotalSatisfaction()`: 50 + soma dos `GameDBSatisfactionModifier`
em `Mood.m_satisfactionModifiers`; lida por `GetTotalSatisfaction()`. Efeito real: eficiência
(`EmployeeComponent.GetEfficiencyPercent`: satisfação × 0,5 + 50 %) e médias do departamento.
**Não existem pedidos de aumento nem demissões espontâneas** (só "demitido" pelo jogador,
`NOTIF_CHARACTER_FIRED`). O cheat 15 não se aplica.

### 13.3 Prestígio / estrelas
`DailyStatistics.m_reputation` (0–1; estrelas = × 5). Por departamento em
`m_todaysStatistics.Calculate()` (pacientes, equipe, mortes, com os pesos `PrestigeModifier*` do
departamento); no hospital, em `Hospital.UpdateCurrentStatistics()`: média dos departamentos que
funcionam + `GetEventReputationModifier()`×0,1 + `GetBudgetReputationModifier()`×0,1 +
`GetInsuranceReputationModifier()`. O dia anterior (`m_statisticsHistory`) dá o bônus de pagamento
e de pacientes (`GetPrestige*LastDay`). Os convênios exigem `m_reputation` por departamento.
Para definir/travar: Postfix em `UpdateCurrentStatistics` (o Runtime Optimizer altera esse
método, mas Postfix roda de qualquer jeito).

### 13.4 Convênios
`InsuranceCompany`: requisitos em `m_requirementsPassed` (todos `true` = disponível, `IsAvailable()`),
contrato em `m_isContracted`/`SetContracted`. Objetivos sequenciais
(`m_objectivesPassed`, `m_activeObjective`, `CheckObjectives`) com recompensa em `ProcessReward`:
dinheiro (`MONEY_GRANT`, `Pay(..., INSURANCE_OBJECTIVES)`), salas, departamentos, mais pacientes,
ambulâncias, internos, bônus de prestígio por N dias (`m_prestigeBonusPercent/DaysLeft`) etc.
**Não há bônus diário/mensal recorrente**: "pagar bônus" = concluir o objetivo atual de cada
convênio e receber a recompensa. Tudo vem do banco (`GameDBInsuranceCompany`), então os
convênios do Additional Insurance Companies entram sozinhos.

### 13.5 Objetivos de missão/desafio
`GlobalScriptManager.GetInstance()`: scripts com `m_stateData.m_objectives`
(`GlobalScriptObjective`, abstrato: `IsCompleted()`, `GetProgressPercent()`, `GetText()`; 10 tipos
`Objective*`). `GetTotalObjectiveCount()`/`GetObjective(i)`; `HasCampaignScript()`,
`HasLevelScript()`. No sandbox não há objetivos (contagem 0). Concluir por código: Postfix em
`IsCompleted()` dos 10 tipos devolvendo `true` para o objetivo escolhido; o script da fase avança.

### 13.6 Hora e velocidade
- Relógio: `DayTime.m_persistentData.m_currentTimeHours` (0–24), avança em
  `DayTime.MultiUpdate(updateCount, deltaTime)`; turnos e abertura/fechamento disparam ao cruzar
  as horas (`OnHospitalOpenForPatients`, `OnHospitalCloseForDayShift`...).
- Velocidade: `GameTimeController.TimeMultiplier` (0 = pausa; botões 1/4/10). Aceita qualquer
  inteiro; o próprio jogo usa **25** no modo `LOCKED`.
- "Pular a noite" do jogo (`SkipUntilMorning`) **não pula**: entra em `LOCKED` (25x) até o turno
  do dia, processando tudo. **Pular para hora** fará o mesmo (avanço rápido até a hora), porque
  saltar direto perderia as janelas de chegada (0,1 h) e embaralharia turnos.
- **Congelar relógio é redundante**: a pausa nativa não bloqueia construção, câmera nem seleção
  (nada nesses sistemas consulta `TimeMultiplier`).
- Câmera: `CameraController.ForceTo(Vector2f, floorIndex)` centraliza (o jogo usa em 13 lugares).
- Eventos para pausa automática: colapso (`PatientState.Collapsing`), morte
  (`BehaviorPatient.Die` e `HospitalizationComponent.Die`), saída sem tratamento
  (`m_untreatedPatients++` em 4 pontos do `BehaviorPatient`).

### 13.7 Sujeira e sangue
Só nascem no `WalkComponent`: sangue em `AddBlood(Vector2i, bool forceBlood)` (paciente com
`GetBleedingLevel() > 0`) e sujeira somando `Behavior.GetFeetPerkModifier()` em `Tile.m_dirtLevel`
enquanto anda. "Sem sujeira" = Prefix pulando `AddBlood` + Postfix zerando `GetFeetPerkModifier`.
Os zeladores não são tocados (só não acham o que limpar); desligou, volta ao normal.

### 13.8 DLC Hospital Services
**Não existe estoque** na farmácia nem na loja de presentes (cheat 25 não se aplica). Preços:
- loja de presentes: tweakable `TWEAKABLE_GIFT_SHOP_GIFT_PRICE` (lido a cada venda,
  `DLCProcedureScriptGiftShop`);
- farmácia: `ProcedureComponent.GetReceiptPillsPrice()` (`DLCProcedureScriptPharmacy`);
- comida: US$ 5 fixos em `ProcedureScriptNeedHunger` com `PaymentCategory.FOOD`.
As vendas da loja e da farmácia entram no departamento `DLC_DPT_ADMINISTRATIVE`.

### 13.9 DLC Infectious Diseases
Não há contágio paciente a paciente: há **surto**. Paciente infeccioso (`BiohazardStretchers` na
doença) internado fora de departamento de infectologia (`IsAtNonInfectiousDepartment`) por mais
que `TWEAKABLE_INFECTIOUS_PATIENT_OUTBREAK_HOURS` dispara o evento mundial
`DLC_WORLD_EVENT_DISEASE_OUTBREAK` (`WorldEventManager.StartGlobalEvent`), que infecta uma
porcentagem da equipe (`Hospital.InfectHospitalStaff`, modificador `DLC_INFECTED`) e exige roupa de
risco biológico. "Desligar contágio" = Prefix bloqueando esse evento quando vem de paciente;
"forçar surto" = chamar o `StartGlobalEvent` como o jogo faz.

### 13.10 Detectar DLC instalada
Pela presença de um tweakable que só o XML da DLC cria (o jogo faz assim em
`SelectDepartmentIconPanelController.IsDLCInstalled`):
`Database.Instance.GetEntry<GameDBTweakableInt>(id) != null`.

| DLC | Tweakable |
|---|---|
| Hospital Services | `DLC_ADMIN_PATHOLOGY_ENABLED`, `DLC_VISITORS_ENABLED` |
| Infectious Diseases | `DLC_INFECTIOUS_DISEASES_ENABLED` |
| Traumatology | `DLC_TRAUMATOLOGY_ENABLED` |
| Doctor Mode | `DLC_DOC_MODE_MODE_ENABLED` |

### 13.11 Outros sistemas pedidos na v1.1
- **Empréstimos**: `Budget.m_loan` (passos de 20.000, teto 500.000; `IncreaseLoan`/`DecreaseLoan`).
  Juros de 1% ao dia em `Hospital.OnDayStart` via `Spend(m_loan / 100, LOAN_INTEREST)`.
- **Custos**: `ExpenseCategory` = BUILDING, HIRING_AGENCY, LOAN_INTEREST, AMBULANCES (inclui a
  manutenção das ambulâncias), PENALTIES, EVENTS, WAGES, TRAINING. Salários são o `WAGES` pago em
  `Department.PayWages`: **o multiplicador de salários é o mesmo que o de custos na categoria
  WAGES**, por isso os dois viram um só. Não há manutenção de equipamento à parte.
- **Desbloquear tudo**: o sandbox já tem (`m_hospitalConfiguration.m_unlockAll`); ao iniciar, o
  jogo chama `Department.Unlock()`/`UnlockHospitalization()` de cada departamento,
  `InsuranceManager.m_state.DEBUG_UnlockRooms()` e `m_ambulancesUnlocked = true`. Objetos
  seguem as salas.
- **Abas**: 10 botões cabem sem mudança (de −231 a +39 no cabeçalho de 536). Ícones novos:
  Hospital 26/25 (cruz), Depuração 30/29 (engrenagens), DLCs glifo 42 (caixa) sobre o quadrado vazio.

### 13.12 Resumo por cheat da v1.1

| # | Cheat | Situação |
|---|---|---|
| 1 | Pular para hora | Avanço rápido até a hora (como o "pular a noite" do jogo) |
| 2 | Congelar relógio | **Redundante**: a pausa nativa já deixa construir e selecionar |
| 3 | 20x e 50x | Sim (`TimeMultiplier` aceita) |
| 4 | Pausa automática | Sim, com botão de centralizar (`ForceTo`) |
| 5 | Prestígio | Sim (Postfix em `UpdateCurrentStatistics`) |
| 6 | Desbloquear convênios | Sim (requisitos cumpridos; assinar continua com o jogador) |
| 7 | Pagar bônus | Vira "concluir objetivo atual de cada convênio" (não há bônus recorrente) |
| 8 | Concluir objetivo | Sim em missão/desafio; desativado no sandbox |
| 9–13 | Pacientes | Sim |
| 14 | Moral no máximo | Sim |
| 15 | Sem aumento/demissão | **Não existe no jogo** |
| 16 | Multiplicador de salários | Junta com o 20 (categoria WAGES) |
| 17–18 | Clonar, promover | Sim |
| 19 | Empréstimos | Sim (pagar, perdoar, juros zero) |
| 20 | Multiplicador de custos | Sim, por `ExpenseCategory` |
| 21 | Saldo do dia | Sim (`DailyStatistics` por departamento) |
| 22 | Desbloquear objetos | Sim (o mesmo do `m_unlockAll` do sandbox) |
| 23 | Sem sujeira | Sim |
| 24 | Sem desgaste | **Sem efeito**: o desgaste nunca é acionado no jogo |
| 25 | Estoque infinito | **Não existe estoque** |
| 26 | Multiplicador de vendas | Sim (loja, farmácia e comida) |
| 27 | Desligar contágio | Sim (bloqueia o surto disparado por paciente) |
| 28 | Forçar surto | Sim |
| 29–33 | Depuração | Sim |
