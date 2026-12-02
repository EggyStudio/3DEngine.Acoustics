# Acoustics cheatsheet

Every public type of `3DEngine.Acoustics` with its members, a line each of its declaration and the
first sentence of its summary.

<!-- written by Cheatsheet.Write from the built library -->
```csharp
interface IAcousticWorld                                 // The world as a host holds it, answering where a ray first meets a surface
bool Cast(Vector3 origin, Vector3 direction, float maxDistance, out AcousticHit hit);  // The first surface along a ray, or false where it meets none within the distance

interface IAcousticField                                 // A host's world as a field of signed distances, for a host that keeps no ray call
float Distance(Vector3 point);                           // The distance in meters from a point to the nearest surface, negative inside a solid

record struct AcousticHit                                // Where a ray met a surface
AcousticHit(float Distance, Vector3 Point, Vector3 Normal, int Surface, bool FromInside);
float Distance { get; init; }                            // The distance in meters from the ray's origin to the hit
Vector3 Point { get; init; }                             // The point of the hit
Vector3 Normal { get; init; }                            // The unit normal at the hit, facing against the ray
int Surface { get; init; }                               // The id of the surface, which AcousticSurfaces maps to what it is made of
bool FromInside { get; init; }                           // True where the ray's origin lies inside a solid and the hit is the solid's far side

record struct Listener                                   // Where the sound is heard from, and the way the listener faces
Listener(Vector3 Position, Vector3 Forward, Vector3 Up, Vector3 Velocity, bool RightHanded = true);
Vector3 Position { get; init; }                          // The position of the ears in meters
Vector3 Forward { get; init; }                           // The direction the listener faces
Vector3 Up { get; init; }                                // The direction of the listener's head
Vector3 Velocity { get; init; }                          // The velocity in meters a second, which sets a Doppler shift
bool RightHanded { get; init; }                          // True where the host's axes are right-handed
Vector3 ToLocal(Vector3 direction);                      // Turns a direction of the host's axes into the listener's own, whose x is to the listener's right, y is up and z is forward

record struct SoundSource                                // A place a sound comes from
SoundSource(int Id, Vector3 Position, Vector3 Velocity, float Radius = 0f, float MaxDistance = 100f);
int Id { get; init; }                                    // A number the host keeps for the source, which a PathSet is found by
Vector3 Position { get; init; }                          // The position in meters
Vector3 Velocity { get; init; }                          // The velocity in meters a second, which sets a Doppler shift
float Radius { get; init; }                              // The radius in meters inside which the sound is as loud as at that radius, since a source of size has no louder place than its surface
float MaxDistance { get; init; }                         // The distance in meters past which the source is silent

record struct AcousticSurface                            // What a surface does to sound, the numbers of a material and the size of the wall they are applied to
AcousticSurface(BandValues Absorption, BandValues Reduction, float ReferenceThickness, float Density, float Scattering, float Thickness, float Modulus = 0f, float Bounce = 0f);
BandValues Absorption { get; init; }                     // The share of energy a bounce takes by band, 0 to 1
BandValues Reduction { get; init; }                      // The sound reduction index in decibels by band at ReferenceThickness
float ReferenceThickness { get; init; }                  // The thickness in meters Reduction was measured at, or zero where the loss is to come from the density
float Density { get; init; }                             // The mass of a cubic meter in kilograms, for the mass law
float Scattering { get; init; }                          // The share of a bounce's energy that is scattered, 0 to 1
float Thickness { get; init; }                           // The thickness in meters of a wall that is one face, which the module charges for a ray that crosses it, or zero for the face of a solid whose thickness it reads from the ray
float Modulus { get; init; }                             // Young's modulus in pascals, for the contact of a body with the surface, or zero where it is not given
float Bounce { get; init; }                              // The share of the speed a body keeps on leaving the surface, 0 to 1, or zero where it is not given
AcousticSurface From(MaterialSound sound, MaterialBody body, float thickness = 0f);  // Builds a surface from what the Materials module holds of a material
ContactBody Flat(float poisson);                         // The surface as the flat of a contact with a ball, from its modulus
IReadOnlyList<Impact> Falls(float speed, float gravity, int count);  // The impacts of a ball that falls again and again on the surface, which keeps Bounce of its speed at each
BandValues ReductionAt(float thickness);                 // The loss in decibels by band of a wall of this surface at a thickness
BandValues Transmission(float thickness);                // The amplitude factor by band of a wall of this surface at a thickness

class AcousticSurfaces                                   // The table from a surface's id to what it does to sound
AcousticSurfaces();
int Count { get; }                                       // How many ids are set
void Set(int id, AcousticSurface surface);               // Sets an id's surface, replacing the one it had
bool TryGet(int id, out AcousticSurface surface);        // Finds an id's surface
AcousticSurface Get(int id);                             // An id's surface

class Air                                                // The air sound travels through, as the speed of sound and what the air takes from each band by the meter
Air(float temperature = 20f, float humidity = 50f, float pressure = 101.325f);  // The air at a temperature, relative humidity and pressure
float Temperature { get; }                               // The temperature in degrees Celsius
float Humidity { get; }                                  // The relative humidity in percent
float Pressure { get; }                                  // The pressure in kilopascals
float SpeedOfSound { get; }                              // The speed of sound in meters a second
BandValues Absorption { get; }                           // The absorption of each octave band in decibels a meter
double AbsorptionAt(double frequency);                   // The absorption of a pure tone in decibels a meter
BandValues Attenuation(float distance);                  // The amplitude factor by band over a distance, 1 at none and less beyond

class FieldCaster                                        // An IAcousticWorld made of an IAcousticField by sphere tracing, for a host that has a field of distances and no ray call
FieldCaster(IAcousticField field, Func<Vector3, int> surfaceAt);  // A caster over a field
IAcousticField Field { get; }                            // The field this caster traces, which the bending round an edge reads for free cells
float Tolerance { get; set; }                            // How near a surface in meters a point is taken to lie on it, above zero
int MaxSteps { get; set; }                               // The most steps a ray takes before it is taken to have missed
bool Cast(Vector3 origin, Vector3 direction, float maxDistance, out AcousticHit hit);  // The first surface along a ray, or false where it meets none within the distance

class Propagation                                        // The sound of a world that changes, as the ways each source reaches the listener
Propagation(AcousticSurfaces surfaces, Air? air = null);  // A propagation over a table of surfaces
AcousticSurfaces Surfaces { get; }                       // What each surface id does to sound
Air Air { get; set; }                                    // The air, which a host replaces as its weather changes
Room Room { get; }                                       // The room the listener is in, empty until the room is traced, and empty where RoomRays is zero
float Skin { get; set; }                                 // How far in meters a ray restarts past a surface it has crossed, above zero
IAcousticField? Field { get; set; }                      // The host's field of signed distances, which the path round an edge reads for free cells, or nothing where the host has none
float Clearance { get; set; }                            // How far in meters from a surface the vertices of a diffracted path lie, above zero
float CellSize { get; set; }                             // The smallest cell in meters of the grid searched for a path round an edge, above zero, which grows where the grid would hold too many cells
int EchoOrder { get; set; }                              // The most bounces of an echo that is found, 0 to 2, where zero finds none
int FanRays { get; set; }                                // The rays in the listener's fan, from 1 to 4096, which the planes of the echoes are found by
int RoomRays { get; set; }                               // The rays the room is read from, from 0 to 8192, where zero traces no room and gives no tail
int TickFrames { get; set; }                             // The updates between two ticks, from 1 to 64
int RayBudget { get; set; }                              // The rays the sources may spend in one update, at least 1
int RoomTicks { get; set; }                              // The ticks one trace of the room is spread over, from 1 to 1024
float EchoMove { get; set; }                             // The meters the listener or a source may move before its echoes are found again, above zero
float EchoTurn { get; set; }                             // The degrees the line from the listener to a source may turn before its echoes are found again, above zero
UpdateCost Cost { get; }                                 // The rays each part spent in the last update
PathSet? Find(int sourceId);                             // The paths of a source from the last update, or none where it was not in it
void Update(IAcousticWorld world, in Listener listener, IReadOnlyList<SoundSource> sources, float seconds);  // Finds the paths of the sources that are due

class PathSet                                            // The ways one source's sound reaches the listener, and what it feeds the room
PathSet();
ReadOnlySpan<AcousticPath> Paths { get; }                // The paths, none where the source is past its distance
BandValues Send { get; }                                 // What the source feeds the room's tail, as amplitude by band
float Occlusion { get; }                                 // How shut the direct line is, from 0 open to 1 shut, by the walls' loss at 1 kHz, for a host that needs one low-pass and no more

record struct Room                                       // The room the listener is in, as the tail of sound it carries on
Room(BandValues DecayTime, BandValues Level, float PreDelay, float Volume, float SurfaceArea, float MeanFreePath, float Openness);
BandValues DecayTime { get; init; }                      // The seconds for the sound to fall by 60 dB, by band
BandValues Level { get; init; }                          // The tail's level at the listener against the direct sound at one meter
float PreDelay { get; init; }                            // The seconds from the direct sound to the first of the tail
float Volume { get; init; }                              // The volume of the room in cubic meters
float SurfaceArea { get; init; }                         // The area of its surfaces in square meters
float MeanFreePath { get; init; }                        // The mean distance in meters between two bounces
float Openness { get; init; }                            // The share of rays that never met a surface, 0 enclosed to 1 open

record struct UpdateCost                                 // The rays each part of one Update spent, which is its cost on any machine and which a host reads to set RayBudget
UpdateCost(int Fan, int Room, int Sources, int Served, int Waiting);
int Fan { get; init; }                                   // The rays of the listener's fan, spent on a tick
int Room { get; init; }                                  // The rays of the room's trace, spent on a tick that retraces it
int Sources { get; init; }                               // The rays spent on sources
int Served { get; init; }                                // The sources traced in this update
int Waiting { get; init; }                               // The sources that were due and kept their last answer, for the budget was spent

class Diffraction                                        // What an edge takes from a sound that bends round it, by the Fresnel number of the detour
double Loss(double fresnelNumber);                       // The decibels an edge holds back at a Fresnel number

record struct AcousticPath                               // One way a sound reaches the listener, with when it arrives, how loud by band and from where
AcousticPath(int Key, PathKind Kind, float Length, float Delay, BandValues Gain, Vector3 Arrival, int Order);
int Key { get; init; }                                   // The identity of the path across updates
PathKind Kind { get; init; }                             // How the sound travels
float Length { get; init; }                              // The meters along the path, which sets the delay at the speed of sound
float Delay { get; init; }                               // The seconds the sound takes
BandValues Gain { get; init; }                           // The amplitude by band, with spreading, air, walls and bounces charged
Vector3 Arrival { get; init; }                           // The unit vector from the listener toward where the sound comes from
int Order { get; init; }                                 // The bounces of a reflection, zero for any other kind

enum PathKind                                            // How a sound reaches the listener along a path
Direct = 0,                                              // A straight line with nothing across it
Transmitted = 1,                                         // A straight line through one or more walls, each taking its reduction
Diffracted = 2,                                          // The shortest way round the edges that block the straight line
Reflected = 3,                                           // A way by bounces off surfaces, the number of them in Order

class Renderer                                           // Plays the paths and the tail the propagation finds as samples, for a host that has no mixer of its own
float RampSeconds = 0.02f;                               // The seconds a path fades in or out, and a band gain takes to reach a new value
float CrossfadeSeconds = 0.1f;                           // The seconds the tail takes to move to a second network when the room's volume has changed by a quarter
float SwapSeconds = 0.001f;                              // The seconds within which a path that has a new key is taken as the same
Renderer(int sampleRate);                                // A renderer for a sample rate
int SampleRate { get; }                                  // The samples a second
float SpeedOfSound { get; set; }                         // The speed of sound in meters a second that the tail's line lengths are set by
HrtfSet? Head { get; set; }                              // The head the stereo overloads hear through, or none
Room Room { get; }                                       // The room the tail is of
int SourceCount { get; }                                 // The sources the renderer holds, not counting those that are fading out
void SetListener(in Listener listener);                  // Gives the renderer the listener, whose axes turn each path's arrival into the head's
void SetRoom(in Room room);                              // Gives the renderer the room the listener is in
void SetPaths(int sourceId, PathSet paths);              // Gives a source the paths and the send of an answer, which it glides to
void RemoveSource(int sourceId);                         // Lets a source's paths and its feed to the tail fade out, and forgets it once they have
void Render(int sourceId, ReadOnlySpan<float> input, Span<float> output);  // Adds what the listener hears of a source's block by its paths to the output, and what it feeds the tail to the block the tail is made from
void RenderTail(Span<float> output);                     // Adds the room's tail of every source, and the fading ends of the sources that were removed, to a block
void Render(int sourceId, ReadOnlySpan<float> input, Span<float> left, Span<float> right);  // Adds what the listener's two ears hear of a source's block by its paths to the two outputs, each path from the direction it arrives, and what it feeds the tail to the block the tail is made from
void RenderTail(Span<float> left, Span<float> right);    // Adds the room's tail of every source, and the fading ends of the sources that were removed, to the two ears' blocks

class HrtfSet                                            // The head-related impulse responses of one measured head, which turn a direction into what each ear hears of a sound that comes from it
string DefaultName = "sadie2/d1";                        // The head that Open takes where none is named, the Neumann KU100 dummy head of SADIE II
string Name { get; }                                     // The name the head was opened by, or the file's name where it was loaded by path
int SampleRate { get; }                                  // The samples a second the responses are at
int Taps { get; }                                        // The samples of a response
int Lead { get; }                                        // The sample of a response at which its onset lies, which a renderer reads its input that much earlier to make up
int Directions { get; }                                  // The directions the head was measured in
float LongestDelay { get; }                              // The most any ear's delay is beyond the earliest ear of the set, in samples
string DefaultDirectory { get; }                         // The folder the repository's heads are copied to beside the built library
IReadOnlyList<string> Available(string? directory = null);  // The names of the heads a folder holds, as set/head
HrtfSet Open(string name = "sadie2/d1", int sampleRate = 0, string? directory = null);  // Reads a head by its name
HrtfSet Load(string path, int sampleRate = 0);           // Reads a head from a file
void Response(Vector3 direction, Span<float> left, Span<float> right, out float leftDelay, out float rightDelay);  // Gives the response of each ear for a direction, with the delay of each ear to be put back

class SpeakerLayout                                      // Where a host's speakers stand round the listener, and the gain each takes of a sound that arrives from a direction
int Count { get; }                                       // The number of speakers, which is the length of the gains
IReadOnlyList<Vector3> Directions { get; }               // The direction of each speaker in the listener's frame, in the order the layout was given
SpeakerLayout Stereo { get; }                            // Two speakers, the left and the right of the listener, panned by the constant-power law
SpeakerLayout Ring(params float[] azimuths);             // Speakers on the listener's horizontal plane at the given azimuths, panned in pairs
SpeakerLayout Sphere(IReadOnlyList<Vector3> directions);  // Speakers in any directions round the listener, panned in triples
void Gains(Vector3 arrival, Span<float> gains);          // Takes the gain of each speaker for a sound that arrives from a direction
void Gains(in Listener listener, Vector3 arrival, Span<float> gains);  // Takes the gain of each speaker for a sound that arrives from a direction of the host's axes

class ModalBody                                          // The ring of a bar or a plate that is struck once, as the frequencies, strengths and decays of its modes, and the samples they add up to
IReadOnlyList<Mode> Modes { get; }                       // The modes by rising frequency
float BarSpeed(float density, float modulus);            // The speed in meters a second of a longitudinal wave along a thin bar, the square root of Young's modulus over the density
float PlateSpeed(float density, float modulus, float poisson);  // The speed in meters a second of a longitudinal wave in a thin plate, which is the bar's speed raised by the plate's stiffening, the factor 1 / (1 - nu^2) under the root
double[] BendingRoots(int count);                        // The roots bL of cos(bL) cosh(bL) = 1 that set a free bar's bending frequencies, the first at 4.730
double BendingShape(double root, double at);             // The free bar's bending mode shape at a root, at a fraction of the length, which has a mean square of one along the bar
ModalBody Bar(float density, float modulus, float length, float width, float thickness, float lossFactor, float strike = 0.3f, float pickup = 0.7f, bool bending = true, int count = 12);  // A free bar of a uniform rectangular section, struck and heard at two places
ModalBody Plate(float density, float modulus, float poisson, float length, float width, float thickness, float lossFactor, (float X, float Y) strike, (float X, float Y) pickup, int count = 12);  // A thin rectangular plate hinged along its edges, struck and heard at two places
ModalBody Struck(ContactPulse pulse);                    // The ring this body gives when a contact strikes it, each mode scaled by the contact's impulse and by the share of the contact's spectrum at the mode's frequency
ModalBody Through(AcousticSurface surface, float thickness);  // The ring as it is heard from the far side of a wall, each mode held back by the wall's reduction index at its own frequency
void Add(Span<float> block, long firstSample, int sampleRate, float gain = 1f);  // Adds the ring to a block of samples

record struct Mode                                       // One mode of a struck body, a pure tone that falls away by itself
Mode(float Frequency, float Amplitude, float Decay);
float Frequency { get; init; }                           // The frequency in hertz
float Amplitude { get; init; }                           // The speed of the surface at the pickup in meters a second that one newton second of strike gives this mode, which is one over kilogram
float Decay { get; init; }                               // The rate in one over seconds at which the amplitude falls by the factor e
float ReverberationTime { get; }                         // The seconds the mode takes to fall 60 decibels

class LossFactors                                        // How much of its vibration a material loses each cycle, as the loss factor of a published table with the source of every row, and the default a material without a row takes
float Default = 0.005f;                                  // The loss factor a material without a row takes, 0.005, which is a figure the module chooses and not one a source prints
IReadOnlyList<LossFactorRow> Rows { get; }               // Every row of the table
LossFactorRow? Find(string material);                    // The row of a material by name, or null where the table has none
float Of(string material);                               // The typical loss factor of a material, or Default where the table has no row for it

record struct LossFactorRow                              // One material's loss factor as the range, or the one figure, a source prints
LossFactorRow(string Material, float Low, float High, string Source);
string Material { get; init; }                           // The name of the material
float Low { get; init; }                                 // The least loss factor the source gives
float High { get; init; }                                // The greatest loss factor the source gives, equal to the least where the source prints one figure
string Source { get; init; }                             // Where the figure is printed, and the table or the sentence of it
float Typical { get; }                                   // The geometric mean of the range, which a ring of the material is given where a host has no figure of its own

class Contact                                            // The contact of two bodies, the time it lasts, the force it gives and the impacts of a bounce, from the Hertz theory
double UnitDuration { get; }                             // The length of a Hertz pulse in the units where its compression is one and its speed at the first touch is one, 2.9432
float ReducedModulus(ContactBody a, ContactBody b);      // The reduced modulus of two bodies, the reciprocal of the sum of (1 minus the square of Poisson's ratio) over the modulus for each
ContactPulse Hertz(ContactBody a, ContactBody b, float speed, float restitution = 1f);  // The contact of two bodies that meet along their normal at a speed
IReadOnlyList<Impact> Bounces(float speed, float restitution, float gravity, int count);  // The impacts of a body dropped on a surface that it bounces from, each at the speed it lands with

record struct ContactBody                                // One of the two bodies of a contact, as the figures the Hertz contact takes of it at the point they touch
ContactBody(float Modulus, float Poisson, float Radius, float Mass);
float Modulus { get; init; }                             // Young's modulus in pascals
float Poisson { get; init; }                             // Poisson's ratio, from 0 up to but not including 0.5
float Radius { get; init; }                              // The radius in meters of the surface's curvature at the point, or infinity for a flat one
float Mass { get; init; }                                // The mass in kilograms that moves in the contact, or infinity for a body that does not
ContactBody Flat(float modulus, float poisson);          // A flat surface of a body that does not move in the contact
ContactBody Ball(float density, float modulus, float poisson, float radius);  // A solid ball, whose mass is the density times the volume of its sphere

record struct ContactPulse                               // The force of one contact over the time it lasts, from the Hertz theory of two elastic bodies pressed together
ContactPulse(float Duration, float PeakForce, float Impulse, float Compression);
float Duration { get; init; }                            // The seconds the bodies are in contact
float PeakForce { get; init; }                           // The greatest force in newtons, in the middle of the contact
float Impulse { get; init; }                             // The area under the force in newton seconds, the figure a ring's strength is scaled by
float Compression { get; init; }                         // The greatest approach of the two bodies in meters
float Force(float time);                                 // The force in newtons at a time after the bodies first touch, zero outside the contact
float Spectrum(float frequency);                         // The share of a ring's strength this contact gives a mode of a frequency, the real part of the force's spectrum over its area, counted from the middle of the pulse

record struct Impact                                     // One impact of a bouncing body, when it lands and how fast
Impact(double Time, float Speed);
double Time { get; init; }                               // The seconds from the first impact
float Speed { get; init; }                               // The speed in meters a second along the normal at the impact

class MadeSource                                         // A source that makes its own samples, from the rings of struck bodies and from filtered noise, and fills the mono block that Render takes, with no recording behind it
float RampSeconds = 0.01f;                               // The seconds over which a change of the noise's level is made, so that no step is heard
MadeSource(int sampleRate, int seed = 1);                // Makes a source with nothing sounding and a clock at zero
int SampleRate { get; }                                  // The samples a second
long Position { get; }                                   // The number of the sample that the next Fill writes first
int Rings { get; }                                       // The strikes that are still sounding
float NoiseLevel { get; }                                // The noise's level, the root mean square of the white noise before the filters, which a change moves toward over RampSeconds
bool Rubbed { get; }                                     // Whether a body is being rubbed, which includes the ring that is left after the rubbing has stopped
void Strike(ModalBody body, float impulse = 1f, double delay = 0);  // Begins a ring, the body struck at a moment from the clock
void SetNoise(float level, float low, float high);       // Sets the noise, white noise through a second-order high-pass at the low edge and a second-order low-pass at the high edge
void SetRub(ModalBody body, float density);              // Sets a body that rubbing excites by a white force, which every mode of the body answers, with the density that ForceDensity gives
void Fill(Span<float> block);                            // Writes the next samples, the rings and the noise, and moves the clock past them
void Skip(long samples);                                 // Moves the clock past samples that nothing was asked for, which a source out of range leaves unrendered

class Rubbing                                            // The noise of two surfaces that slide or roll over each other, as the force that the roughness of the surfaces puts into the body that rings, from the speed of the sliding, the friction and a stated roughness per class of surface
float ReferenceRoughness = 1E-06f;                       // The roughness in meters at which the law's ratio is one, a micrometer
float ReferenceSpeed = 1f;                               // The sliding speed in meters a second at which the law's ratio is one
float RoughnessExponent = 1f;                            // The exponent m of the roughness, inside the ranges 0.8 to 1.2 and 0.8 to 1.16 that the two measurements print
float SpeedExponent = 0.85f;                             // The exponent n of the speed, inside the ranges 0.6 to 1.1 and 0.7 to 0.96 that the two measurements print
float Scale = 0.001f;                                    // The spectral density in newtons over the square root of hertz that each newton of friction force gives at the reference roughness and speed, which is the module's own choice of how loud the noise is
float GroundSteel = 4E-07f;                              // The roughness Ra of a ground steel surface, 0.4 micrometers
float LappedSteel = 1E-07f;                              // The roughness Ra of a lapped steel surface, 0.1 micrometers
float SandedWood = 1.97E-06f;                            // The roughness Ra of sanded wood, 1.97 micrometers, measured on birch
float SteelOnSteel = 0.42f;                              // The kinetic coefficient of friction of clean dry steel on steel, 0.42, as the Engineering ToolBox table of friction coefficients prints it
float OakOnOak = 0.48f;                                  // The kinetic coefficient of friction of clean dry oak on oak with the grain, 0.48, as the same table prints it
float ForceDensity(float friction, float load, float roughness, float speed);  // The spectral density of the force that rubbing puts into a body
```
